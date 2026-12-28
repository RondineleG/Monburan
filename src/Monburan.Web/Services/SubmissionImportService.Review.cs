using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Monburan.Core.DTOs.Request;
using Monburan.Core.Entities;
using Monburan.Core.Enums;
using Monburan.Core.Interfaces.Services;
using Monburan.Core.Services;
using Monburan.Core.UseCases.Submissions;
using Monburan.Core.ValueObjects;
using Monburan.Web.Data;
using Monburan.Web.Repositories;

namespace Monburan.Web.Services;

public sealed partial class SubmissionImportService
{
    public async Task<(int Version, string SourceRef)?> FindForModerationAsync(Guid id, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var key = Id.Create(id);
        var item = await db.SubmissionImports.AsNoTracking().Where(x => x.SubmissionId == key)
            .Select(x => new { x.Version, x.SourceRef }).SingleOrDefaultAsync(ct);
        return item is null ? null : (item.Version, item.SourceRef);
    }

    public async Task<ImportOutcome> PrepareAsync(Guid actor, Guid id, PrepareSubmissionRequest input, CancellationToken ct)
    {
        if (input.Version < 0 || input.Note?.Length > 2000 || input.Title?.Length > 200 ||
            input.CompanyName?.Length > 200 || input.Description?.Length > 2000 ||
            input.ApplicationUrl?.Length > 500 || input.ApplicationContact?.Length > 200 ||
            input.ApplicationInstructions?.Length > 2000 || input.SourceName?.Length > 200 ||
            input.CboCode?.Length > 10 || input.Channel?.Length > 32 || (string.IsNullOrWhiteSpace(input.Note) && string.IsNullOrWhiteSpace(input.Title)))
            return Invalid("Dados de preparação inválidos.");

        await using var db = await factory.CreateDbContextAsync(ct);
        var key = Id.Create(id);
        var row = await db.SubmissionImports.SingleOrDefaultAsync(x => x.SubmissionId == key, ct);
        if (row is null) return Missing();
        if (row.OwnerId == actor) return new(403, Error: "O autor não pode moderar sua importação.");
        if (row.Version != input.Version || !await db.JobSubmissions.AsNoTracking().AnyAsync(
            x => x.Id == key && !x.IsDeleted &&
            (x.Status == ESubmissionStatus.Pending || x.Status == ESubmissionStatus.NeedsMoreInformation), ct))
            return Conflict();
        row.PreparedBy = actor;
        row.Preparation = JsonSerializer.Serialize(input);
        row.Version++;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict(); }
        return new(200, new { id, row.Version });
    }

    public async Task<ImportOutcome> ReviewAsync(Guid actor, string email, Guid id, string key,
        ReviewSubmissionRequest input, CancellationToken ct)
    {
        if (!ValidKey(key)) return new(400, Error: "Informe uma Idempotency-Key válida.");
        if (input.Version < 0 || input.Decision is not ("approved" or "rejected" or "changes_requested"))
            return Invalid("Decisão ou versão inválida.");
        var reviewKey = Key(key);
        var hash = Hash(JsonSerializer.SerializeToUtf8Bytes(new { id, input }));
        await using var db = await factory.CreateDbContextAsync(ct);
        async Task<ImportOutcome?> ReplayAsync()
        {
            var previous = await db.SubmissionReviews.AsNoTracking()
                .SingleOrDefaultAsync(x => x.ActorId == actor && x.ReviewKey == reviewKey, ct);
            return previous is null ? null : previous.RequestHash != hash ? Conflict()
                : new(200, new ReviewReceipt(id, previous.CreatedAt, previous.Decision));
        }
        if (await ReplayAsync() is { } replay) return replay;
        var submissionId = Id.Create(id);
        var row = await db.SubmissionImports.SingleOrDefaultAsync(x => x.SubmissionId == submissionId, ct);
        if (row is null) return Missing();
        if (row.Version != input.Version) return await ReplayAsync() ?? Conflict();
        if (row.OwnerId == actor || row.PreparedBy != actor) return new(403, Error: "Preparação de outro moderador.");
        var data = JsonSerializer.Deserialize<PrepareSubmissionRequest>(row.Preparation!)!;
        var submission = await db.JobSubmissions.SingleAsync(x => x.Id == submissionId, ct);
        var status = input.Decision switch
        {
            "approved" => ESubmissionStatus.Approved,
            "rejected" => ESubmissionStatus.Rejected,
            _ => ESubmissionStatus.NeedsMoreInformation
        };
        if (submission.IsDeleted || !JobSubmissionRules.CanTransition(submission.Status, status))
            return await ReplayAsync() ?? Conflict();

        if (status == ESubmissionStatus.Approved)
        {
            if (string.IsNullOrWhiteSpace(data.Title) || string.IsNullOrWhiteSpace(data.SourceName)
                || data.Channel is not ("ExternalUrl" or "WhatsApp" or "Email" or "OnSite"))
                return Invalid("Confirme título, origem pública e canal externo.");
            submission.Title = data.Title.Trim();
            submission.SourceDescription = data.SourceName.Trim();
            submission.CompanyName = data.CompanyName?.Trim();
            submission.Description = data.Description?.Trim();
            var request = new ModerateJobSubmissionRequest
            {
                Actor = new AdminActor(actor.ToString(), email), SubmissionId = id, Decision = ESubmissionDecision.Approve,
                Channel = Enum.Parse<EApplicationChannel>(data.Channel), ExpirationDate = data.ExpirationDate?.UtcDateTime,
                ApplicationUrl = data.ApplicationUrl, ApplicationInstructions = data.ApplicationInstructions,
                ApplicationContact = data.ApplicationContact, CboCode = data.CboCode,
                SalaryMin = data.SalaryMin, SalaryMax = data.SalaryMax, SalaryPeriod = data.SalaryPeriod
            };
            var built = ModerateJobSubmissionUseCase.BuildJob(submission, request, validator);
            if (built.Job is null) return Invalid("Campos da publicação ou destino da candidatura inválidos.");
            JobRepository.AddCreation(db, built.Job);
            submission.ApprovedJobId = built.Job.Id;
        }
        else if (string.IsNullOrWhiteSpace(data.Note))
            return Invalid("A decisão exige justificativa.");

        // Precisão do PostgreSQL: manter o mesmo instante na resposta e no replay.
        var now = clock.GetUtcNow().UtcDateTime;
        now = now.AddTicks(-(now.Ticks % 10));
        row.Version++;
        row.Preparation = null;
        row.PreparedBy = null;
        submission.Status = status;
        submission.ModeratedAt = now;
        submission.ModerationNote = data.Note;
        submission.ModeratedBy = actor.ToString();
        db.JobSubmissionHistories.Add(new JobSubmissionHistory
        {
            Id = Id.Create(Guid.NewGuid()), SubmissionId = submissionId, TenantId = "default",
            Status = status, Note = data.Note, ActorId = actor.ToString()
        });
        db.AdminAuditEntries.Add(new AdminAuditEntry
        {
            Id = Id.Create(Guid.NewGuid()), TenantId = "default", ActorId = actor.ToString(), ActorEmail = email,
            Action = AdminAuditActions.SubmissionDecided, TargetType = AdminAuditActions.SubmissionTarget,
            TargetLabel = submission.Title, TargetId = id.ToString(), Details = input.Decision
        });
        db.SubmissionReviews.Add(new SubmissionReview
        {
            ActorId = actor, ReviewKey = reviewKey, RequestHash = hash, SubmissionId = submissionId,
            Decision = input.Decision, CreatedAt = now
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (Collision(ex)) { return await ReplayAsync() ?? Conflict(); }
        return new(200, new ReviewReceipt(id, now, input.Decision));
    }
}
