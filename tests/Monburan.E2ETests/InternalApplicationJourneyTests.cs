using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Monburan.E2ETests;

public sealed class InternalApplicationJourneyTests(PlaywrightFixture fixture) : E2ETestBase(fixture)
{
    private sealed class LocalJourneyFactAttribute : FactAttribute
    {
        public LocalJourneyFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("MO_BASE_ATS") != "1")
                Skip = "Exige API local descartável com flags de recomendação, snapshot e encerramento.";
        }
    }

    private static async Task<JsonElement> SendAsync(HttpClient client, HttpMethod method, string path,
        object? data = null, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var message = new HttpRequestMessage(method, path);
        if (data is not null) message.Content = JsonContent.Create(data);
        using var response = await client.SendAsync(message);
        if (response.StatusCode != expected)
        {
            var title = response.Content.Headers.ContentType?.MediaType == "application/problem+json"
                ? (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString() : null;
            Assert.Fail($"{method} {path} retornou {response.StatusCode}, esperado {expected}. {title}");
        }
        return response.IsSuccessStatusCode && response.Content.Headers.ContentLength != 0
            ? await response.Content.ReadFromJsonAsync<JsonElement>()
            : default;
    }

    private static async Task<HttpClient> RegisterAsync(string role)
    {
        Assert.True(new Uri(BaseUrl).IsLoopback);
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(BaseUrl) };
        var user = await SendAsync(client, HttpMethod.Post, "/api/auth/register", new
        {
            accountType = role, name = "Conta de teste", email = $"{Guid.NewGuid():N}@example.com",
            password = TestPassword, confirmPassword = TestPassword
        }, HttpStatusCode.Created);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            user.GetProperty("accessToken").GetString());
        return client;
    }

    [LocalJourneyFact]
    public async Task Matching_ApplySnapshotAndHistory_RejectsOtherAccountsAndClosedJob()
    {
        using var owner = await RegisterAsync("advertiser");
        using var otherCompany = await RegisterAsync("advertiser");
        using var candidate = await RegisterAsync("candidate");
        using var outsider = await RegisterAsync("candidate");
        var role = $"Analista{Guid.NewGuid():N}";
        var job = await SendAsync(owner, HttpMethod.Post, "/api/v1/jobs", new
        {
            title = role, description = "Verificar entregas de software", expirationDate = DateTime.UtcNow.AddDays(7)
        }, HttpStatusCode.Created);
        var jobId = job.GetProperty("id").GetGuid();
        var status = $"/api/v1/jobs/{jobId}/status";
        await SendAsync(otherCompany, HttpMethod.Put, status, new { newStatus = "Closed" }, HttpStatusCode.NotFound);

        const string recommended = "/api/v1/jobs/recommended";
        var basic = await SendAsync(candidate, HttpMethod.Get, recommended);
        Assert.NotEmpty(basic.GetProperty("jobs").EnumerateArray());
        await SendAsync(candidate, HttpMethod.Put, "/api/v1/candidates/me/career-profile", new { desiredRole = role });
        var ranked = (await SendAsync(candidate, HttpMethod.Get, recommended)).GetProperty("jobs");
        var selected = ranked.EnumerateArray().Single(j => j.GetProperty("id").GetGuid() == jobId);
        Assert.True(selected.GetProperty("recommendationScore").GetInt32() > 0);
        Assert.NotEmpty(selected.GetProperty("recommendationFactors").EnumerateArray());
        var replay = (await SendAsync(candidate, HttpMethod.Get, recommended)).GetProperty("jobs");
        Assert.Equal(ranked.EnumerateArray().Select(j => j.GetProperty("id").GetGuid()),
            replay.EnumerateArray().Select(j => j.GetProperty("id").GetGuid()));

        var original = new { title = "Currículo original", summary = "Experiência em testes", isActive = true };
        var resume = await SendAsync(candidate, HttpMethod.Post, "/api/v1/resumes", original, HttpStatusCode.Created);
        var resumeId = resume.GetProperty("id").GetGuid();
        var resumeUrl = $"/api/v1/resumes/{resumeId}";
        await SendAsync(outsider, HttpMethod.Get, resumeUrl, expected: HttpStatusCode.Forbidden);
        const string applications = "/api/v1/applications";
        var submission = new { jobId, resumeId };
        candidate.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var application = await SendAsync(candidate, HttpMethod.Post, applications, submission, HttpStatusCode.Created);
        var id = application.GetProperty("id").GetGuid();
        var repeated = await SendAsync(candidate, HttpMethod.Post, applications, submission);
        Assert.Equal(id, repeated.GetProperty("id").GetGuid());
        await SendAsync(candidate, HttpMethod.Put, resumeUrl, original with { title = "Versão posterior" });
        var received = await SendAsync(owner, HttpMethod.Get, $"/api/v1/jobs/{jobId}/applications");
        Assert.Equal(original.title, Assert.Single(received.EnumerateArray()).GetProperty("resumeSnapshot")
            .GetProperty("title").GetString());

        var historyUrl = $"{applications}/{id}/history";
        await SendAsync(outsider, HttpMethod.Get, historyUrl, expected: HttpStatusCode.NotFound);
        await SendAsync(owner, HttpMethod.Put, $"{applications}/{id}/status", new { newStatus = "Rejected" });
        await SendAsync(owner, HttpMethod.Put, $"{applications}/{id}/status", new { newStatus = "Viewed" }, HttpStatusCode.Conflict);
        await SendAsync(owner, HttpMethod.Put, status, new { newStatus = "Closed" });
        await SendAsync(outsider, HttpMethod.Post, applications, new { jobId }, HttpStatusCode.Conflict);
        var history = await SendAsync(candidate, HttpMethod.Get, historyUrl);
        Assert.Equal(["Sent", "Rejected"], history.EnumerateArray().Select(item => item.GetProperty("status").GetString()));
        var search = await SendAsync(outsider, HttpMethod.Get, $"/api/v1/jobs?searchTerm={role}");
        Assert.Empty(search.GetProperty("jobs").EnumerateArray());
    }
}
