using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using FluentAssertions;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Monburan.Web.Data;
using Microsoft.Extensions.DependencyInjection;

using Monburan.Core.DTOs.Request;
using Monburan.Core.DTOs.Response;
using Monburan.Core.Entities;
using Monburan.Core.Enums;
using Monburan.Core.Interfaces.Services;
using Monburan.Core.ValueObjects;
using Monburan.Web.Models;
using Monburan.Web.Services;

namespace Monburan.ApiTests;

/// <summary>M09/HI-MO: emissão revogável de token do titular e consulta mínima consentida de vagas.</summary>
public sealed class IntegrationTokensApiTests : IClassFixture<MonburanApiFactory>
{
    private const string CandidateEmail = "joao.silva@email.com";
    private const string Password = "Monburan123";
    private static readonly AdminActor Actor = new(Guid.NewGuid().ToString(), "admin@monburan.com.br");

    private readonly MonburanApiFactory _factory;
    private readonly HttpClient _client;

    public IntegrationTokensApiTests(MonburanApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public void IntegrationMigrationTargetRetainsTheJobAndApplicationSchema()
    {
        using var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=fixture").Options);
        var migrations = context.GetService<IMigrationsAssembly>();
        var migration = migrations.CreateMigration(
            migrations.Migrations["20261126202711_IntegracaoHiMarshall"], context.Database.ProviderName!);
        var model = migration.TargetModel;

        model.FindEntityType("Monburan.Core.Entities.IntegrationToken").Should().NotBeNull();
        model.FindEntityType("Monburan.Core.Entities.JobRevision").Should().NotBeNull();
        model.FindEntityType("Monburan.Core.Entities.Job")!.FindProperty("PublicationType").Should().NotBeNull();
        model.FindEntityType("Monburan.Core.Entities.Application")!.FindProperty("ResumeSnapshotJson").Should().NotBeNull();
    }

    [Fact]
    public async Task TokenJobsRead_ReturnsOnlyPublicMinimumJobFields_AndRevocationBlocksReplay()
    {
        await EnableIntegrationFlagAsync();
        var accessToken = await LoginAsync();
        var created = await CreateTokenAsync(accessToken, ["jobs:read"]);
        created.GetProperty("token").GetString().Should().StartWith("mbi_");
        created.GetProperty("scopes").EnumerateArray().Select(scope => scope.GetString()).Should().Contain("jobs:read");

        using var jobsRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/integrations/jobs");
        jobsRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", created.GetProperty("token").GetString());
        var jobs = await _client.SendAsync(jobsRequest);

        jobs.StatusCode.Should().Be(HttpStatusCode.OK, await jobs.Content.ReadAsStringAsync());
        var body = await jobs.Content.ReadFromJsonAsync<JsonElement>();
        var first = body.GetProperty("jobs").EnumerateArray().First();
        first.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
        first.GetProperty("applyUrl").GetString().Should().Contain("/jobs/");
        first.TryGetProperty("salaryMin", out _).Should().BeFalse();
        first.TryGetProperty("resume", out _).Should().BeFalse();
        first.TryGetProperty("financial", out _).Should().BeFalse();

        var revoke = await SendBearerAsync(HttpMethod.Delete, $"/api/v1/integrations/tokens/{created.GetProperty("id").GetGuid()}", accessToken);
        revoke.StatusCode.Should().Be(HttpStatusCode.NoContent, await revoke.Content.ReadAsStringAsync());

        using var replay = new HttpRequestMessage(HttpMethod.Get, "/api/v1/integrations/jobs");
        replay.Headers.Authorization = new AuthenticationHeaderValue("Bearer", created.GetProperty("token").GetString());
        using var rejected = await _client.SendAsync(replay);
        rejected.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await rejected.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("token_invalid");
    }

    [Fact]
    public async Task Jobs_WithoutTokenOrJobsScope_AreBlocked()
    {
        await EnableIntegrationFlagAsync();
        (await _client.GetAsync("/api/v1/integrations/jobs")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var accessToken = await LoginAsync();
        var readinessOnly = await CreateTokenAsync(accessToken, ["readiness:read"]);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/integrations/jobs");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", readinessOnly.GetProperty("token").GetString());

        using var response = await _client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("scope_missing");
    }


    [Fact]
    public async Task Jobs_DeactivatedHolder_IsBlockedEvenBeforeTokenExpiry()
    {
        await EnableIntegrationFlagAsync();
        const string maria = "maria.santos@email.com";
        var accessToken = await LoginAsync(maria);
        var created = await CreateTokenAsync(accessToken, ["jobs:read"]);

        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByEmailAsync(maria);
            user.Should().NotBeNull();
            user!.IsActive = false;
            (await users.UpdateAsync(user)).Succeeded.Should().BeTrue();
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/integrations/jobs");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", created.GetProperty("token").GetString());
        (await _client.SendAsync(request)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ReadinessToken_ReportsScopesAndSummary_ThenRevocationBlocksBoth()
    {
        await EnableIntegrationFlagAsync();
        var ownerToken = await LoginAsync();
        var issued = await CreateTokenAsync(ownerToken, ["readiness:read"]);
        var token = issued.GetProperty("token").GetString()!;
        issued.GetProperty("value").GetGuid().Should().Be(issued.GetProperty("id").GetGuid());

        using var info = await SendBearerAsync(HttpMethod.Get, "/api/v1/integrations/token-info", token);
        info.StatusCode.Should().Be(HttpStatusCode.OK);
        info.Headers.CacheControl!.NoStore.Should().BeTrue();
        var infoBody = await info.Content.ReadFromJsonAsync<JsonElement>();
        infoBody.GetProperty("scopes").EnumerateArray().Select(item => item.GetString()).Should().Equal("readiness:read");

        using var summary = await SendBearerAsync(HttpMethod.Get, "/api/v1/integrations/readiness-summary", token);
        summary.StatusCode.Should().Be(HttpStatusCode.OK);
        summary.Headers.CacheControl!.NoStore.Should().BeTrue();
        var body = await summary.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("candidateId").GetGuid().Should().NotBeEmpty();
        body.GetProperty("email").GetString().Should().Be(CandidateEmail);
        body.GetProperty("activePlan").GetString().Should().Be("Premium Anual");
        body.GetProperty("hasInternationalJobs").GetBoolean().Should().BeTrue();
        body.TryGetProperty("token", out _).Should().BeFalse();

        using var revoke = await SendBearerAsync(HttpMethod.Delete, $"/api/v1/integrations/tokens/{issued.GetProperty("id").GetGuid()}", ownerToken);
        revoke.StatusCode.Should().Be(HttpStatusCode.NoContent);
        foreach (var path in new[] { "/api/v1/integrations/token-info", "/api/v1/integrations/readiness-summary" })
        {
            using var rejected = await SendBearerAsync(HttpMethod.Get, path, token);
            rejected.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await rejected.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("token_invalid");
        }
    }

    [Fact]
    public async Task JobsToken_CanReadScopesButCannotReadReadiness()
    {
        await EnableIntegrationFlagAsync();
        var issued = await CreateTokenAsync(await LoginAsync(), ["jobs:read"]);
        var token = issued.GetProperty("token").GetString()!;

        using var info = await SendBearerAsync(HttpMethod.Get, "/api/v1/integrations/token-info", token);
        info.StatusCode.Should().Be(HttpStatusCode.OK);
        using var summary = await SendBearerAsync(HttpMethod.Get, "/api/v1/integrations/readiness-summary", token);
        summary.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await summary.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("scope_missing");
    }

    [Fact]
    public async Task InternationalFeed_UsesLivePlanAndFlag_AndProjectsOnlyEligibleJobs()
    {
        const string feedFlag = "integracao-himarshall-feed-internacional";
        const string jobsFlag = "vagas-internacionais";
        const string path = "/api/v1/integrations/jobs?searchTerm=fixture-feed";
        await EnableIntegrationFlagAsync();
        var email = $"feed-{Guid.NewGuid():N}@test.com";
        using var registration = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            accountType = "candidate", name = "Candidato feed", email, password = Password, confirmPassword = Password
        });
        registration.StatusCode.Should().Be(HttpStatusCode.Created);
        var jwt = (await registration.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
        var issued = await CreateTokenAsync(jwt, ["readiness:read", "jobs:read"]);
        var token = issued.GetProperty("token").GetString()!;

        await SetFlagAsync(feedFlag, true);
        try
        {
            using var noPlan = await SendBearerAsync(HttpMethod.Get, path, token);
            noPlan.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await noPlan.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("jobs_plan_required");

            using var scope = _factory.Services.CreateScope();
            await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
            var candidate = await db.Candidates.SingleAsync(row => row.Email == email);
            var premium = await db.SubscriptionPlans.FirstAsync(row => row.Audience == EPlanAudience.Candidate && row.HasInternationalJobs);
            db.Subscriptions.RemoveRange(db.Subscriptions.Where(row => row.CandidateId == candidate.Id));
            db.Subscriptions.Add(new Subscription { CandidateId = candidate.Id, PlanId = premium.Id, Status = ESubscriptionStatus.Active });
            db.Jobs.AddRange(FeedJob("ES   ", "internacional", 5), FeedJob("BR", "nacional", 5), FeedJob("PT", "expirada", -1));
            await db.SaveChangesAsync();

            using var disabled = await SendBearerAsync(HttpMethod.Get, path, token);
            disabled.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await disabled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("jobs_disabled");
            using var summary = await SendBearerAsync(HttpMethod.Get, "/api/v1/integrations/readiness-summary", token);
            (await summary.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("hasInternationalJobs").GetBoolean().Should().BeTrue();

            await SetFlagAsync(jobsFlag, true);
            using var allowed = await SendBearerAsync(HttpMethod.Get, path, token);
            allowed.StatusCode.Should().Be(HttpStatusCode.OK, await allowed.Content.ReadAsStringAsync());
            var body = await allowed.Content.ReadFromJsonAsync<JsonElement>();
            var job = body.GetProperty("data").EnumerateArray().ToArray().Should().ContainSingle().Which;
            job.GetProperty("country").GetString().Should().Be("ES");
            job.TryGetProperty("salaryMin", out _).Should().BeFalse();
            body.GetProperty("totalCount").GetInt32().Should().Be(1);
        }
        finally
        {
            await SetFlagAsync(jobsFlag, false);
            await SetFlagAsync(feedFlag, false);
        }
    }

    private static Job FeedJob(string country, string title, int days) => new()
    {
        Id = Id.Create(Guid.NewGuid()), Title = $"fixture-feed {title}", Description = "Vaga sintética",
        TenantId = "default", Status = EJobStatus.Active, ExpirationDate = DateTime.UtcNow.AddDays(days),
        Location = new JobLocation { Country = country }
    };

    [Fact]
    public async Task TokenEndpoints_RequireCandidateBearerAndRejectUnknownScopes()
    {
        await EnableIntegrationFlagAsync();
        (await _client.PostAsJsonAsync("/api/v1/integrations/tokens", new { name = "x", scopes = new[] { "jobs:read" }, expiresInDays = 30 }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var accessToken = await LoginAsync();
        var response = await SendBearerAsync(HttpMethod.Post, "/api/v1/integrations/tokens", accessToken,
            new { name = "x", scopes = new[] { "admin:write" }, expiresInDays = 30 });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private Task EnableIntegrationFlagAsync() => SetFlagAsync("integracao-himarshall", true);

    private async Task SetFlagAsync(string name, bool enabled)
    {
        using var scope = _factory.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<FeatureFlagAdminService>();
        var existing = (await admin.ListFlagsAsync()).FirstOrDefault(flag => flag.Name == name);
        var result = await admin.SaveFlagAsync(new FeatureFlagInput(existing is null ? null : existing.Id.Value, name, "Flag de teste", enabled, [], null), Actor);
        result.Status.Should().Be(EResultStatus.Success);
    }

    private async Task<string> LoginAsync(string email = CandidateEmail)
    {
        var login = await _client.PostAsJsonAsync("/api/auth/login", new UserLoginRequest { Email = email, Password = Password });
        login.StatusCode.Should().Be(HttpStatusCode.OK, await login.Content.ReadAsStringAsync());
        return (await login.Content.ReadFromJsonAsync<UserLoginResponse>())!.AccessToken!;
    }

    private async Task<JsonElement> CreateTokenAsync(string accessToken, string[] scopes)
    {
        var response = await SendBearerAsync(HttpMethod.Post, "/api/v1/integrations/tokens", accessToken,
            new { name = "teste-himarshall", scopes, expiresInDays = 30 });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<HttpResponseMessage> SendBearerAsync(HttpMethod method, string url, string accessToken, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request);
    }
}
