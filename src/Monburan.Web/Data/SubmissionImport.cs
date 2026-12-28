using Microsoft.EntityFrameworkCore;
using Monburan.Core.Entities;
using Monburan.Core.ValueObjects;

namespace Monburan.Web.Data;

// Referência privada exclusiva de M03. Após o consumo, a retenção passa à sugestão.
public sealed class SubmissionUpload
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }
    public required string Digest { get; set; }
    public required string ContentType { get; set; }
    public required string StorageKey { get; set; }
    public int Size { get; set; }
    public DateTime ExpiresAt { get; set; }
    public Guid? ConsumedBy { get; set; }
}

public sealed class SubmissionImport
{
    public Id SubmissionId { get; set; } = null!;
    public Guid OwnerId { get; set; }
    public required string ImportKey { get; set; }
    public required string RequestHash { get; set; }
    public required string SourceRef { get; set; }
    public int Version { get; set; }
    public Guid? PreparedBy { get; set; }
    public string? Preparation { get; set; }

    internal static void Configure(ModelBuilder model)
    {
        var uploads = model.Entity<SubmissionUpload>();
        uploads.HasIndex(x => x.ExpiresAt).HasFilter("\"ConsumedBy\" IS NULL");
        uploads.Property(x => x.ConsumedBy).IsConcurrencyToken();
        uploads.HasIndex(x => new { x.OwnerId, x.Digest }).IsUnique().HasFilter("\"ConsumedBy\" IS NOT NULL");

        var imports = model.Entity<SubmissionImport>();
        imports.HasKey(x => x.SubmissionId);
        imports.HasOne<JobSubmission>().WithOne().HasForeignKey<SubmissionImport>(x => x.SubmissionId);
        imports.Property(x => x.Version).IsConcurrencyToken();
        imports.HasIndex(x => new { x.OwnerId, x.ImportKey }).IsUnique();

        var reviews = model.Entity<SubmissionReview>();
        reviews.HasKey(x => new { x.ActorId, x.ReviewKey });
        reviews.HasOne<SubmissionImport>().WithMany().HasForeignKey(x => x.SubmissionId);
    }
}

public sealed class SubmissionReview
{
    public Guid ActorId { get; set; }
    public required string ReviewKey { get; set; }
    public required string RequestHash { get; set; }
    public Id SubmissionId { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public required string Decision { get; set; }
}
