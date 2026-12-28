using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Monburan.Core.DTOs.Request;
using Monburan.Core.Entities;
using Monburan.Core.Enums;
using Monburan.Core.Interfaces.Services;
using Monburan.Core.Interfaces.Storage;
using Monburan.Core.Interfaces.Validations;
using Monburan.Core.Services;
using Monburan.Core.ValueObjects;
using Monburan.Web.Data;
using Npgsql;
using SkiaSharp;

namespace Monburan.Web.Services;

public sealed record ImportOutcome(int Code, object? Data = null, string? Error = null);
public sealed record UploadReceipt(Guid UploadId, string Digest, string Type, DateTime ExpiresAt);
public sealed record ImportReceipt(Guid Id, string Status);
public sealed record ReviewReceipt(Guid Id, DateTime CreatedAt, string Status);

public sealed partial class SubmissionImportService(
    IDbContextFactory<ApplicationDbContext> factory, IEvidenceStorage storage,
    ISubmissionRateLimiter limiter, IEntityValidator<Job> validator, TimeProvider clock)
{
    private static ImportOutcome Invalid(string error) => new(422, Error: error);
    private static ImportOutcome Missing() => new(404, Error: "Referência indisponível.");
    private static ImportOutcome Conflict() => new(409, Error: "Conflito de versão, evidência ou chave de reenvio.");
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static string Key(string value) => Hash(Encoding.UTF8.GetBytes(value));
    private static bool ValidKey(string? key) => key is { Length: >= 8 and <= 128 } && key.All(c => c is >= '!' and <= '~' && c != ',');
    private static bool Collision(DbUpdateException exception) => exception is DbUpdateConcurrencyException
        || exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    public async Task<ImportOutcome> UploadAsync(Guid owner, byte[] bytes, string type, CancellationToken ct)
    {
        if (bytes.Length is 0 or > (int)JobSubmissionRules.MaxEvidenceBytes || !JobSubmissionRules.HasImageSignature(bytes, type))
            return Invalid("Formato ou tamanho inválido.");
        if (!limiter.TryAcquire($"m03:{owner:N}", out _))
            return new(429, Error: "Limite de imagens atingido.");
        if (!Decodable(bytes))
            return Invalid("Imagem inválida ou resolução excessiva.");

        await using var db = await factory.CreateDbContextAsync(ct);
        var upload = new SubmissionUpload
        {
            Id = Guid.NewGuid(), OwnerId = owner, ContentType = type, Size = bytes.Length,
            ExpiresAt = clock.GetUtcNow().UtcDateTime.AddHours(1), Digest = Hash(bytes),
            StorageKey = await storage.SaveAsync(bytes, type, ct)
        };
        try
        {
            db.SubmissionUploads.Add(upload);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(upload.StorageKey, CancellationToken.None);
            throw;
        }
        return new(201, new UploadReceipt(upload.Id, upload.Digest, type, upload.ExpiresAt));
    }

    private static bool Decodable(byte[] bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.Info.Width <= 0 || codec.Info.Height <= 0 ||
            (long)codec.Info.Width * codec.Info.Height > 12_000_000 || codec.FrameCount > 1)
            return false;
        using var bitmap = new SKBitmap(codec.Info.Width, codec.Info.Height);
        return codec.GetPixels(bitmap.Info, bitmap.GetPixels()) == SKCodecResult.Success;
    }

    public async Task<ImportOutcome> ImportAsync(Guid owner, string key, ImportSubmissionRequest input, CancellationToken ct)
    {
        if (!ValidKey(key)) return new(400, Error: "Informe uma Idempotency-Key válida.");
        if (string.IsNullOrWhiteSpace(input.SourceRef) || input.SourceRef.Length > 128 ||
            input.Evidence is not { Length: >= 1 and <= JobSubmissionRules.MaxEvidences } ||
            input.Evidence.Any(x => x is null || x.UploadId == Guid.Empty || x.Digest is not { Length: 64 } ||
                !JobSubmissionRules.AllowedImageTypes.Contains(x.Type)) ||
            input.Evidence.Select(x => x.Digest).Distinct().Count() != input.Evidence.Length)
            return Invalid("Origem ou evidências inválidas.");
        var hash = Hash(JsonSerializer.SerializeToUtf8Bytes(input));
        var importKey = Key(key);
        await using var db = await factory.CreateDbContextAsync(ct);
        async Task<ImportOutcome?> ReplayAsync()
        {
            var previous = await db.SubmissionImports.AsNoTracking()
                .SingleOrDefaultAsync(x => x.OwnerId == owner && x.ImportKey == importKey, ct);
            return previous is null ? null : previous.RequestHash != hash ? Conflict()
                : new(202, new ImportReceipt(previous.SubmissionId.Value, "completed"));
        }
        if (await ReplayAsync() is { } replay) return replay;

        var ids = input.Evidence.Select(x => x.UploadId).ToArray();
        var rows = await db.SubmissionUploads.Where(x => x.OwnerId == owner && ids.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync(ct);
        if (rows.Count != ids.Length) return Missing();
        if (rows.Sum(x => x.Size) > JobSubmissionRules.MaxTotalBytes) return Invalid("Limite de 15 MiB.");
        var submission = new JobSubmission
        {
            Id = Id.Create(Guid.NewGuid()), Title = "Importação pendente de revisão",
            TenantId = "default", Status = ESubmissionStatus.Pending, CreatedBy = owner.ToString()
        };
        foreach (var row in rows)
        {
            if (row.ConsumedBy != null) return await ReplayAsync() ?? Conflict();
            if (row.ExpiresAt <= clock.GetUtcNow().UtcDateTime) return Missing();
            var image = input.Evidence.Single(x => x.UploadId == row.Id);
            if (row.Digest != image.Digest || row.ContentType != image.Type)
                return Invalid("Tipo ou digest divergente.");
            byte[]? content;
            try { content = await storage.ReadAsync(row.StorageKey, ct); }
            catch (IOException) { return new(503, Error: "Armazenamento indisponível. Tente novamente."); }
            if (content is null || Hash(content) != row.Digest) return Invalid("Evidência indisponível ou alterada.");
            row.ConsumedBy = submission.Id.Value;
            submission.Evidences.Add(new JobSubmissionEvidence
            {
                Id = Id.Create(Guid.NewGuid()), SubmissionId = submission.Id, FileName = row.Id.ToString("N"),
                Size = row.Size, StorageKey = row.StorageKey, ContentType = row.ContentType,
                Sha256 = row.Digest, TenantId = "default"
            });
        }
        submission.History.Add(new JobSubmissionHistory
        {
            Id = Id.Create(Guid.NewGuid()), SubmissionId = submission.Id, ActorId = owner.ToString(),
            Status = submission.Status, TenantId = "default"
        });
        db.JobSubmissions.Add(submission);
        db.SubmissionImports.Add(new SubmissionImport
        {
            SubmissionId = submission.Id, OwnerId = owner, SourceRef = input.SourceRef,
            ImportKey = importKey, RequestHash = hash
        });
        try
        {
            // A transação implícita grava o recibo, a sugestão e o consumo exclusivo de todas as imagens.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (Collision(ex))
        {
            return await ReplayAsync() ?? Conflict();
        }
        return new(202, new ImportReceipt(submission.Id.Value, "completed"));
    }

    public async Task<ImportOutcome> GetAsync(Guid owner, bool isAdmin, Guid id, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var key = Id.Create(id);
        var record = await db.SubmissionImports.AsNoTracking()
            .SingleOrDefaultAsync(x => x.SubmissionId == key && (x.OwnerId == owner || isAdmin), ct);
        if (record is null) return Missing();
        var item = await db.JobSubmissions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == key && !x.IsDeleted, ct);
        if (item is null) return Missing();
        return new(200, new { id, record.SourceRef, record.Version, status = item.Status.ToString(),
            requiresReview = item.Status is ESubmissionStatus.Pending or ESubmissionStatus.NeedsMoreInformation,
            jobId = item.ApprovedJobId?.Value });
    }
}
