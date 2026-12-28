using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Monburan.Web.Data;
using Monburan.Web.Services;

namespace Monburan.ApiTests;

public sealed class ConsentedJobsTests(MonburanApiFactory factory) : IClassFixture<MonburanApiFactory>
{
    [Theory]
    [InlineData("expired", 403)]
    [InlineData("other", 403)]
    [InlineData("revoked", 403)]
    [InlineData("unavailable", 503)]
    [InlineData("pressure", 429)]
    [InlineData("malformed", 503)]
    public async Task ReadAsync_RefusesUnverifiedGrantOnEveryAttempt(string scenario, int expected)
    {
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var serviceKey = Guid.NewGuid().ToString("N");
        var callbackKey = Guid.NewGuid().ToString("N");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["HiMarshall:JobsKey"] = serviceKey,
            ["HiMarshall:IntrospectionKey"] = callbackKey,
            ["HiMarshall:BaseUrl"] = "https://himarshall.invalid",
            ["App:PublicBaseUrl"] = "https://monburan.invalid"
        }).Build();
        var id = Guid.NewGuid();
        var token = "mbi_" + Guid.NewGuid().ToString("N");
        var subject = IntegrationTokenService.Hash("hi-mo/jobs.read/v1:" + token);
        using var remote = new Callback(scenario, callbackKey, id, subject);
        var service = new ConsentedJobs(config, remote, new EphemeralDataProtectionProvider(),
            services.GetRequiredService<ApplicationDbContext>(), services.GetRequiredService<IntegrationTokenService>(),
            TimeProvider.System);
        var request = new DefaultHttpContext().Request;
        request.Headers["X-Consent-Id"] = id.ToString("D");
        request.Headers["X-Consent-Proof"] = "opaque";
        request.Headers["X-HiMarshall-Service"] = callbackKey;
        service.Authenticated(request).Should().BeFalse();
        request.Headers["X-HiMarshall-Service"] = serviceKey;
        service.Authenticated(request).Should().BeTrue();
        for (var i = 0; i < 2; i++)
        {
            var result = await service.ReadAsync(request, token, CancellationToken.None);
            ((IStatusCodeHttpResult)result).StatusCode.Should().Be(expected);
        }
        remote.Count.Should().Be(2);
    }

    private sealed class Callback(string scenario, string key, Guid id, string subject)
        : HttpMessageHandler, IHttpClientFactory
    {
        public int Count { get; private set; }
        public HttpClient CreateClient(string name) => new(this, false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Count++;
            request.RequestUri!.AbsolutePath.Should().Be($"/api/v1/integrations/monburan/consents/{id:D}/introspect");
            request.Headers.Authorization!.Parameter.Should().Be(key);
            request.Headers.GetValues("X-Consent-Proof").Single().Should().Be("opaque");
            (await request.Content!.ReadAsStringAsync(cancellationToken)).Should().Be("{\"scope\":\"jobs.read\"}");
            if (scenario == "unavailable") throw new HttpRequestException();
            if (scenario == "pressure") return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = scenario switch
                {
                    "malformed" => new StringContent("{"),
                    "revoked" => JsonContent.Create(new { active = false }),
                    _ => JsonContent.Create(new
                    {
                        active = true, consentVersion = 1, subjectRef = scenario == "other" ? "another" : subject,
                        expiresAt = DateTimeOffset.UtcNow.AddMinutes(scenario == "expired" ? -1 : 1)
                    })
                }
            };
        }
    }
}
