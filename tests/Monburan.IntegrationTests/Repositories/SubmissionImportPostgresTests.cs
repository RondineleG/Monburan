using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Monburan.Core.DTOs.Request;
using Monburan.Core.Interfaces.Storage;
using Monburan.Core.Validations;
using Monburan.IntegrationTests.Infrastructure;
using Monburan.Web.Services;
using NSubstitute;
using SkiaSharp;

namespace Monburan.IntegrationTests.Repositories;

public sealed class SubmissionImportPostgresTests(PostgresDatabase postgres) : IClassFixture<PostgresDatabase>
{
    private readonly IEvidenceStorage _storage = Substitute.For<IEvidenceStorage>();

    private SubmissionImportService CreateService(SubmissionRateLimiter limiter) =>
        new(postgres.ContextFactory, _storage, limiter, new JobValidator(), TimeProvider.System);

    private async Task<ImportSubmissionRequest> UploadAsync(SubmissionImportService service, Guid owner, SKColor color)
    {
        using var bitmap = new SKBitmap(2, 2);
        bitmap.Erase(color);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var bytes = png.ToArray();
        var key = Guid.NewGuid().ToString();
        _storage.SaveAsync(Arg.Any<byte[]>(), "image/png", Arg.Any<CancellationToken>()).Returns(key);
        _storage.ReadAsync(key, Arg.Any<CancellationToken>()).Returns(bytes);
        var outcome = await service.UploadAsync(owner, bytes, "image/png", default);
        Assert.Equal(201, outcome.Code);
        var upload = Assert.IsType<UploadReceipt>(outcome.Data);
        return new("referencia-privada", [new(upload.UploadId, upload.Digest, upload.Type)]);
    }

    private static PrepareSubmissionRequest Preparation(int version) =>
        new(version, null, "Engenheiro de testes", "Empresa sintética", "Validação de sistemas", "Empresa",
            DateTimeOffset.UtcNow.AddDays(5), "ExternalUrl", "https://example.invalid/jobs", null, null);

    [Fact]
    public async Task ConcurrentImportAndReview_CommitOneJobAndAuditWithStableReceipts()
    {
        await using var db = postgres.CreateContext();
        await db.Database.MigrateAsync();
        using var limiter = new SubmissionRateLimiter();
        var service = CreateService(limiter);
        var owner = Guid.NewGuid();
        var admin = Guid.NewGuid();
        var input = await UploadAsync(service, owner, SKColors.Blue);
        Assert.Equal(404, (await service.ImportAsync(admin, "import-1", input, default)).Code);
        var changed = input.Evidence[0] with { Digest = new string('0', 64) };
        Assert.Equal(422, (await service.ImportAsync(owner, "import-1", input with { Evidence = [changed] }, default)).Code);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.ImportAsync(owner, "import-1", input, default)));
        Assert.All(attempts, x => Assert.Equal(202, x.Code));
        var receipt = Assert.IsType<ImportReceipt>(attempts[0].Data);
        Assert.All(attempts, x => Assert.Equal(receipt, x.Data));
        Assert.Equal(409, (await service.ImportAsync(owner, "import-1", input with { SourceRef = "outra" }, default)).Code);
        Assert.Equal(409, (await service.ImportAsync(owner, "import-2", input, default)).Code);
        var duplicate = await UploadAsync(service, owner, SKColors.Blue);
        Assert.Equal(409, (await service.ImportAsync(owner, "import-3", duplicate, default)).Code);
        var id = receipt.Id;
        Assert.Equal(404, (await service.GetAsync(admin, false, id, default)).Code);
        Assert.Equal(403, (await service.PrepareAsync(owner, id, Preparation(0), default)).Code);
        Assert.Equal(200, (await service.PrepareAsync(admin, id, Preparation(0), default)).Code);
        Assert.Equal(409, (await service.PrepareAsync(admin, id, Preparation(0), default)).Code);
        Task<ImportOutcome> Decide(Guid actor, string key, int version, string decision = "approved") =>
            service.ReviewAsync(actor, "test@example.invalid", id, key, new(version, decision), default);
        Assert.Equal(403, (await Decide(Guid.NewGuid(), "review-1", 1)).Code);
        Assert.Equal(409, (await Decide(admin, "review-1", 0)).Code);
        Assert.False(await db.Jobs.AnyAsync(j => j.CreatedBy == admin.ToString()));
        var reviews = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Decide(admin, "review-1", 1)));
        Assert.All(reviews, response =>
        {
            Assert.Equal(200, response.Code);
            Assert.Equal(reviews[0].Data, response.Data);
        });
        Assert.Equal(409, (await Decide(admin, "review-1", 1, "rejected")).Code);
        Assert.Equal(409, (await Decide(admin, "review-2", 1)).Code);
        var job = await db.Jobs.SingleAsync(j => j.CreatedBy == admin.ToString());
        Assert.Equal("Empresa", job.SourceName);
        Assert.Equal("Engenheiro de testes", job.Title);
        Assert.Equal(1, await db.AdminAuditEntries.CountAsync(x => x.TargetId == id.ToString()));
        Assert.Equal(1, await db.SubmissionImports.CountAsync(x => x.OwnerId == owner));
    }

    [Fact]
    public async Task RejectsExpiredUploadAndRequiresNoteBeforeRequestingChanges()
    {
        await using var db = postgres.CreateContext();
        await db.Database.MigrateAsync();
        using var limiter = new SubmissionRateLimiter();
        var service = CreateService(limiter);
        var owner = Guid.NewGuid();
        var admin = Guid.NewGuid();
        var input = await UploadAsync(service, owner, SKColors.Red);
        var row = await db.SubmissionUploads.SingleAsync(x => x.Id == input.Evidence[0].UploadId);
        row.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
        Assert.Equal(404, (await service.ImportAsync(owner, "import-1", input, default)).Code);
        await using var provider = new ServiceCollection().AddSingleton(postgres.ContextFactory)
            .AddSingleton(_storage).BuildServiceProvider();
        using var cleanup = new EvidenceRetentionBackgroundService(provider, new ConfigurationBuilder().Build(),
            TimeProvider.System, NullLogger<EvidenceRetentionBackgroundService>.Instance);
        await cleanup.PurgeAsync(default);
        await _storage.Received(1).DeleteAsync(row.StorageKey, Arg.Any<CancellationToken>());
        Assert.False(await db.SubmissionUploads.AsNoTracking().AnyAsync(x => x.Id == row.Id));
        var valid = await UploadAsync(service, owner, SKColors.Green);
        var saved = await db.SubmissionUploads.AsNoTracking().SingleAsync(x => x.Id == valid.Evidence[0].UploadId);
        var original = await _storage.ReadAsync(saved.StorageKey, default);
        _storage.ReadAsync(saved.StorageKey, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<byte[]?>(new IOException()), Task.FromResult(original));
        Assert.Equal(503, (await service.ImportAsync(owner, "import-1", valid, default)).Code);
        var receipt = Assert.IsType<ImportReceipt>((await service.ImportAsync(owner, "import-1", valid, default)).Data);
        var used = await db.SubmissionUploads.SingleAsync(x => x.Id == saved.Id);
        used.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
        await cleanup.PurgeAsync(default);
        await _storage.DidNotReceive().DeleteAsync(used.StorageKey, Arg.Any<CancellationToken>());
        var id = receipt.Id;
        Assert.Equal(200, (await service.PrepareAsync(admin, id, Preparation(0), default)).Code);
        Assert.Equal(422, (await service.ReviewAsync(admin, "", id, "review-1", new(1, "changes_requested"), default)).Code);
        Assert.Equal(200, (await service.PrepareAsync(admin, id, Preparation(1) with { Note = "Ajustar prazo" }, default)).Code);
        Assert.Equal(200, (await service.ReviewAsync(admin, "", id, "review-2", new(2, "changes_requested"), default)).Code);
        Assert.Equal(200, (await service.PrepareAsync(admin, id, Preparation(3) with { Note = "Prazo expirado" }, default)).Code);
        Assert.Equal(200, (await service.ReviewAsync(admin, "", id, "review-3", new(4, "rejected"), default)).Code);
        Assert.False(await db.Jobs.AnyAsync(j => j.CreatedBy == admin.ToString()));
    }
}
