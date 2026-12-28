using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Monburan.Core.Entities;
using Monburan.Core.Enums;
using Monburan.Core.ValueObjects;
using Monburan.IntegrationTests.Infrastructure;
using Monburan.Web.Repositories;

namespace Monburan.IntegrationTests.Repositories;

public sealed class JobSubmissionRepositoryPostgresTests(PostgresDatabase database) : IClassFixture<PostgresDatabase>
{
    [Fact]
    public async Task ConcurrentDecisions_OnlyOneIsSaved_WithItsOwnHistory()
    {
        await using (var db = database.CreateContext())
            await db.Database.MigrateAsync();
        var repository = new JobSubmissionRepository(database.ContextFactory);
        var submission = new JobSubmission
        {
            Id = Id.Create(Guid.NewGuid()), Title = "Sugestão concorrente", Status = ESubmissionStatus.Pending, TenantId = "default"
        };
        (await repository.CreateAsync(submission)).Status.Should().Be(EResultStatus.Success);
        var decisions = new List<JobSubmission>();
        foreach (var status in new[] { ESubmissionStatus.Approved, ESubmissionStatus.Rejected })
        {
            var decision = (await repository.GetByIdAsync(submission.Id)).Data!;
            decision.Status = status;
            decision.ModeratedBy = status.ToString();
            decision.History.Add(new JobSubmissionHistory
            {
                Id = Id.Create(Guid.NewGuid()), SubmissionId = submission.Id, Status = status, ActorId = status.ToString(), TenantId = "default"
            });
            decisions.Add(decision);
        }

        var results = await Task.WhenAll(decisions.Select(d => repository.CommitDecisionAsync(d, null)));

        results.Count(r => r.Status == EResultStatus.Success).Should().Be(1);
        results.Count(r => r.Status == EResultStatus.DomainError).Should().Be(1);
        var saved = (await repository.GetByIdAsync(submission.Id)).Data!;
        saved.History.Should().ContainSingle();
        saved.History.Single().Status.Should().Be(saved.Status);
        saved.ModeratedBy.Should().Be(saved.Status.ToString());
    }

    [Fact]
    public async Task ConcurrentApprovals_OnlyPublishTheWinningJobAndRevision()
    {
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync();
        var repository = new JobSubmissionRepository(database.ContextFactory);
        var submission = new JobSubmission
        {
            Id = Id.Create(Guid.NewGuid()), Title = "Sugestão com duas aprovações", TenantId = "default"
        };
        (await repository.CreateAsync(submission)).Status.Should().Be(EResultStatus.Success);

        async Task<EResultStatus> ApproveAsync(JobSubmission decision, Job job)
        {
            decision.Status = ESubmissionStatus.Approved;
            decision.ApprovedJobId = job.Id;
            decision.ModeratedBy = job.CreatedBy;
            return (await repository.CommitDecisionAsync(decision, job)).Status;
        }

        var firstDecision = (await repository.GetByIdAsync(submission.Id)).Data!;
        var secondDecision = (await repository.GetByIdAsync(submission.Id)).Data!;
        var first = MakeJob("moderador-1");
        var second = MakeJob("moderador-2");

        var results = await Task.WhenAll(ApproveAsync(firstDecision, first), ApproveAsync(secondDecision, second));
        results.Should().BeEquivalentTo([EResultStatus.Success, EResultStatus.DomainError]);

        var approved = (await repository.GetByIdAsync(submission.Id)).Data!;
        var winningJobId = approved.ApprovedJobId!.Value;
        var jobs = await db.Jobs.AsNoTracking().Where(job => job.Id == first.Id || job.Id == second.Id).ToListAsync();
        jobs.Should().ContainSingle().Which.Id.Value.Should().Be(winningJobId);
        var revisions = await db.JobRevisions.AsNoTracking().Where(row => row.JobId == first.Id || row.JobId == second.Id).ToListAsync();
        revisions.Should().ContainSingle().Which.JobId.Value.Should().Be(winningJobId);
    }

    private static Job MakeJob(string actor) => new()
    {
        Id = Id.Create(Guid.NewGuid()), Title = "Vaga aprovada", Description = "Evidência sintética de aprovação",
        TenantId = "default", CreatedBy = actor, Status = EJobStatus.Active,
        ExpirationDate = DateTime.UtcNow.AddDays(7)
    };
}
