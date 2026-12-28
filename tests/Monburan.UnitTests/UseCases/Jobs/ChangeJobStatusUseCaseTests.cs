using FluentAssertions;

using Monburan.Core.Entities;
using Monburan.Core.Enums;
using Monburan.Core.Interfaces.Repositories;
using Monburan.Core.Interfaces.Repositories.Base;
using Monburan.Core.Interfaces.Services;
using Monburan.Core.Requests;
using Monburan.Core.UseCases.JobAlerts;
using Monburan.Core.UseCases.Jobs;
using Monburan.Core.UseCases.Notifications;
using Monburan.Core.UseCases.Subscriptions;
using Monburan.Core.ValueObjects;

using Microsoft.Extensions.Logging;

using NSubstitute;

namespace Monburan.UnitTests.UseCases.Jobs;

public class ChangeJobStatusUseCaseTests
{
    private readonly Guid _advertiserId = Guid.NewGuid();
    private readonly IJobRepository _jobs = Substitute.For<IJobRepository>();
    private readonly IJobRepository _jobQueries = Substitute.For<IJobRepository>();
    private readonly ChangeJobStatusUseCase _useCase;

    public ChangeJobStatusUseCaseTests()
    {
        var subscriptions = Substitute.For<ISubscriptionRepository>();
        subscriptions.GetActiveByAdvertiserIdAsync(Arg.Any<Id>()).Returns(RequestResult<Subscription?>.Success(null));
        var plans = Substitute.For<IBaseRepository<SubscriptionPlan>>();
        plans.GetAllAsync(Arg.Any<int>(), Arg.Any<int>()).Returns(RequestResult<IEnumerable<SubscriptionPlan>>.Success(
            [new SubscriptionPlan { Name = CheckJobLimitUseCase.FreePlanName, MaxJobs = 5, IsActive = true }]));
        _jobQueries.CountActiveByAdvertiserAsync(Arg.Any<Guid>()).Returns(1);

        _jobs.UpdateStatusAsync(Arg.Any<Job>(), Arg.Any<EJobStatus>(), Arg.Any<string>()).Returns(call =>
        {
            var job = call.Arg<Job>();
            job.UpdatedBy = call.ArgAt<string>(2);
            return RequestResult<Job>.Success(job);
        });
        var flags = Substitute.For<IFeatureFlags>();
        flags.IsEnabledAsync(Arg.Any<string>(), Arg.Any<System.Security.Claims.ClaimsPrincipal?>(), Arg.Any<CancellationToken>()).Returns(true);
        _useCase = new ChangeJobStatusUseCase(_jobs, new CheckJobLimitUseCase(subscriptions, plans, _jobQueries), flags, Substitute.For<ICurrentPrincipalAccessor>(), AlertNotifier(), Substitute.For<ILogger<ChangeJobStatusUseCase>>());
    }

    private static NotifyJobAlertsOnJobCreatedUseCase AlertNotifier()
    {
        var alerts = Substitute.For<IJobAlertRepository>();
        alerts.ListActiveAsync(Arg.Any<CancellationToken>()).Returns(RequestResult<IEnumerable<JobAlert>>.Success([]));
        var notifications = Substitute.For<INotificationRepository>();
        return new NotifyJobAlertsOnJobCreatedUseCase(
            alerts,
            notifications,
            new CreateNotificationUseCase(notifications),
            Substitute.For<ILogger<NotifyJobAlertsOnJobCreatedUseCase>>());
    }

    [Fact]
    public async Task Pause_ActiveJob_Succeeds()
    {
        var job = Arrange(EJobStatus.Active, DateTime.UtcNow.AddDays(10));

        var result = await _useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, _advertiserId, EJobStatus.Paused));

        result.Status.Should().Be(EResultStatus.Success);
        result.Data!.Status.Should().Be("Paused");
        job.UpdatedBy.Should().Be(_advertiserId.ToString());
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(0)]
    public async Task Reactivate_ExpiredJobWithPastDate_IsRejected(int days)
    {
        var job = Arrange(EJobStatus.Expired, DateTime.UtcNow.Date.AddDays(days));

        var result = await _useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, _advertiserId, EJobStatus.Active));

        result.Status.Should().Be(EResultStatus.DomainError);
        result.Message.Should().Contain("data de expiração");
        await _jobs.DidNotReceive().UpdateStatusAsync(Arg.Any<Job>(), Arg.Any<EJobStatus>(), Arg.Any<string>());
    }

    [Fact]
    public async Task Reactivate_WhenPlanLimitReached_IsRejected()
    {
        var job = Arrange(EJobStatus.Paused, DateTime.UtcNow.AddDays(10));
        _jobQueries.CountActiveByAdvertiserAsync(_advertiserId).Returns(5);

        var result = await _useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, _advertiserId, EJobStatus.Active));

        result.Status.Should().Be(EResultStatus.DomainError);
        result.Message.Should().Contain("5 vagas ativas");
    }



    [Fact]
    public async Task Publish_DraftJob_Succeeds()
    {
        var job = Arrange(EJobStatus.Draft, DateTime.UtcNow.AddDays(10));

        var result = await _useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, _advertiserId, EJobStatus.Active));

        result.Status.Should().Be(EResultStatus.Success);
        result.Data!.Status.Should().Be("Active");
    }

    [Fact]
    public async Task Close_ActiveJob_Succeeds()
    {
        var job = Arrange(EJobStatus.Active, DateTime.UtcNow.AddDays(10));

        var result = await _useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, _advertiserId, EJobStatus.Closed));

        result.Status.Should().Be(EResultStatus.Success);
        result.Data!.Status.Should().Be("Closed");
    }

    [Fact]
    public async Task Close_ExpiredJob_SucceedsWithoutPlanLimitCheck()
    {
        var job = Arrange(EJobStatus.Expired, DateTime.UtcNow.AddDays(-2));
        _jobQueries.CountActiveByAdvertiserAsync(_advertiserId).Returns(5);

        var result = await _useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, _advertiserId, EJobStatus.Closed));

        result.Status.Should().Be(EResultStatus.Success);
        result.Data!.Status.Should().Be("Closed");
    }

    [Fact]
    public async Task Reactivate_ClosedJob_IsRejected()
    {
        var job = Arrange(EJobStatus.Closed, DateTime.UtcNow.AddDays(10));

        var result = await _useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, _advertiserId, EJobStatus.Active));

        result.Status.Should().Be(EResultStatus.DomainError);
        await _jobs.DidNotReceive().UpdateStatusAsync(Arg.Any<Job>(), Arg.Any<EJobStatus>(), Arg.Any<string>());
    }



    [Fact]
    public async Task Close_WhenModerationWinsTheRace_ReturnsConflict()
    {
        var job = Arrange(EJobStatus.Active, DateTime.UtcNow.AddDays(10));
        _jobs.UpdateStatusAsync(Arg.Any<Job>(), Arg.Any<EJobStatus>(), Arg.Any<string>()).Returns(call =>
        {
            var requested = call.Arg<Job>();
            requested.Status = EJobStatus.Hidden;
            return RequestResult<Job>.Success(requested);
        });

        var result = await _useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, _advertiserId, EJobStatus.Closed));

        result.Status.Should().Be(EResultStatus.Conflict);
        result.Data.Should().BeNull();
    }

    [Fact]
    public async Task PublishDraft_WhenDraftFeatureIsDisabled_IsRejected()
    {
        var job = Arrange(EJobStatus.Draft, DateTime.UtcNow.AddDays(10));
        var flags = Substitute.For<IFeatureFlags>();
        flags.IsEnabledAsync(CreateJobUseCase.DraftJobFeature, Arg.Any<System.Security.Claims.ClaimsPrincipal?>(), Arg.Any<CancellationToken>()).Returns(false);
        flags.IsEnabledAsync(ChangeJobStatusUseCase.CloseJobFeature, Arg.Any<System.Security.Claims.ClaimsPrincipal?>(), Arg.Any<CancellationToken>()).Returns(true);
        var subscriptions = Substitute.For<ISubscriptionRepository>();
        var plans = Substitute.For<IBaseRepository<SubscriptionPlan>>();
        var useCase = new ChangeJobStatusUseCase(_jobs, new CheckJobLimitUseCase(subscriptions, plans, _jobQueries), flags, Substitute.For<ICurrentPrincipalAccessor>(), AlertNotifier(), Substitute.For<ILogger<ChangeJobStatusUseCase>>());

        var result = await useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, _advertiserId, EJobStatus.Active));

        result.Status.Should().Be(EResultStatus.DomainError);
        await _jobs.DidNotReceive().UpdateStatusAsync(Arg.Any<Job>(), Arg.Any<EJobStatus>(), Arg.Any<string>());
    }

    [Fact]
    public async Task Close_WhenFeatureIsDisabled_IsRejected()
    {
        var job = Arrange(EJobStatus.Active, DateTime.UtcNow.AddDays(10));
        var flags = Substitute.For<IFeatureFlags>();
        flags.IsEnabledAsync(Arg.Any<string>(), Arg.Any<System.Security.Claims.ClaimsPrincipal?>(), Arg.Any<CancellationToken>()).Returns(false);
        var subscriptions = Substitute.For<ISubscriptionRepository>();
        var plans = Substitute.For<IBaseRepository<SubscriptionPlan>>();
        var useCase = new ChangeJobStatusUseCase(_jobs, new CheckJobLimitUseCase(subscriptions, plans, _jobQueries), flags, Substitute.For<ICurrentPrincipalAccessor>(), AlertNotifier(), Substitute.For<ILogger<ChangeJobStatusUseCase>>());

        var result = await useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, _advertiserId, EJobStatus.Closed));

        result.Status.Should().Be(EResultStatus.DomainError);
        await _jobs.DidNotReceive().UpdateStatusAsync(Arg.Any<Job>(), Arg.Any<EJobStatus>(), Arg.Any<string>());
    }

    [Fact]
    public async Task JobOfAnotherAdvertiser_IsReportedAsNotFound()
    {
        var job = Arrange(EJobStatus.Active, DateTime.UtcNow.AddDays(10));

        var result = await _useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, Guid.NewGuid(), EJobStatus.Paused));

        result.Status.Should().Be(EResultStatus.EntityNotFound);
        await _jobs.DidNotReceive().UpdateStatusAsync(Arg.Any<Job>(), Arg.Any<EJobStatus>(), Arg.Any<string>());
    }

    [Fact]
    public async Task UnsupportedTargetStatus_IsValidationError()
    {
        var job = Arrange(EJobStatus.Active, DateTime.UtcNow.AddDays(10));

        var result = await _useCase.ExecuteAsync(new ChangeJobStatusRequest(job.Id.Value, _advertiserId, EJobStatus.Rejected));

        result.ValidationResult.Errors.Should().NotBeEmpty();
    }

    private Job Arrange(EJobStatus status, DateTime expiration)
    {
        var job = new Job
        {
            Id = Id.Create(Guid.NewGuid()),
            AdvertiserId = Id.Create(_advertiserId),
            Title = "Vaga",
            Description = "Descrição da vaga",
            Status = status,
            ExpirationDate = expiration,
            TenantId = "default"
        };
        _jobs.GetByIdAsync(Arg.Is<Id>(id => id == job.Id)).Returns(RequestResult<Job>.Success(job));
        return job;
    }
}
