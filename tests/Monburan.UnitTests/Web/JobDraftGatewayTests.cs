using System.Net;
using System.Security.Claims;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Monburan.Core.Interfaces.Services;
using Monburan.Core.UseCases.Submissions;
using Monburan.Web.Services;
using NSubstitute;

namespace Monburan.UnitTests.Web;

public sealed class JobDraftGatewayTests
{
    private const string Key = "chave-do-consumidor-teste";
    private readonly AiStubHandler _handler = new();
    private readonly AiListLogger<OpenAiProtocol> _log = new();
    private readonly IFeatureFlags _flags = Substitute.For<IFeatureFlags>();
    private readonly ICurrentPrincipalAccessor _principal = Substitute.For<ICurrentPrincipalAccessor>();

    private JobDraftGateway Gateway(string url = "https://gateway.example/v1/", string key = Key, bool dev = false)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Ai:JobDraftGateway:BaseUrl"] = url,
            ["Ai:JobDraftGateway:ApplicationKey"] = key
        }).Build();
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(dev ? Environments.Development : Environments.Production);
        return new JobDraftGateway(config, env, _flags, _principal, [new OpenAiProtocol(new HttpClient(_handler), _log)]);
    }

    private static AiCompletionRequest Request(int count = 1, int size = 3, string mime = "image/png") =>
        new([new("system", "Instruções"), new("user", "Imagem", Enumerable.Repeat(new AiImage(mime, new byte[size]), count).ToArray())], true);

    [Fact]
    public async Task UsesCurrentUserForEveryFlagCheck()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity("moderador"));
        _principal.User.Returns(user);
        _flags.IsEnabledAsync(ExtractJobDraftUseCase.GatewayFeature, user).Returns(false, true);
        var gateway = Gateway();
        (await gateway.IsEnabledAsync(default)).Should().BeFalse();
        (await gateway.IsEnabledAsync(default)).Should().BeTrue();
    }

    [Fact]
    public async Task PostsOnlyToDedicatedAliasAndSendsKeyInHeader()
    {
        _handler.Respond(HttpStatusCode.OK, """{"choices":[{"message":{"content":"{}"}}]}""");
        await Gateway().CompleteAsync(Request(), default);
        _handler.Request!.RequestUri.Should().Be(new Uri("https://gateway.example/v1/chat/completions"));
        _handler.Request.Headers.Authorization!.ToString().Should().Be("Bearer " + Key);
        _handler.Body.Should().NotContain(Key).And.Contain("data:image/png;base64,AAAA");
        using var body = JsonDocument.Parse(_handler.Body!);
        body.RootElement.GetProperty("model").GetString().Should().Be("monburan-vision");
        body.RootElement.GetProperty("max_tokens").GetInt32().Should().Be(1200);
        Gateway("http://127.0.0.1:18738/v1", dev: true).IsConfigured.Should().BeTrue();
    }

    [Theory]
    [InlineData("http://127.0.0.1/v1", Key, false)]
    [InlineData("http://gateway.example/v1", Key, true)]
    [InlineData("https://gateway.example/v1?x=1", Key, false)]
    [InlineData("https://user@gateway.example/v1", Key, false)]
    [InlineData("https://gateway.example:9443/v1", Key, false)]
    [InlineData("https://gateway.example/", Key, false)]
    [InlineData("https://gateway.example/v1", "", false)]
    [InlineData("https://gateway.example/v1", "invalid\r\nheader", false)]
    public async Task InvalidConfigurationDoesNotSend(string url, string key, bool dev)
    {
        var gateway = Gateway(url, key, dev);
        gateway.IsConfigured.Should().BeFalse();
        await Assert.ThrowsAsync<AiClientException>(() => gateway.CompleteAsync(Request(), default));
        _handler.Request.Should().BeNull();
    }

    [Theory]
    [InlineData(0, 1, "image/png")]
    [InlineData(5, 1, "image/png")]
    [InlineData(1, 1, "image/gif")]
    [InlineData(1, 2097153, "image/webp")]
    [InlineData(3, 2097152, "image/jpeg")]
    public async Task EnforcesVisionLimitsBeforeNetwork(int count, int size, string mime)
    {
        await Assert.ThrowsAsync<AiClientException>(() => Gateway().CompleteAsync(Request(count, size, mime), default));
        _handler.Request.Should().BeNull();
    }

    [Theory]
    [InlineData(502, AiFailureKind.ProviderError)]
    [InlineData(429, AiFailureKind.RateLimited)]
    [InlineData(403, AiFailureKind.Unauthorized)]
    [InlineData(200, AiFailureKind.InvalidResponse)]
    public async Task RejectsErrorsWithoutLoggingTheirBody(int status, AiFailureKind failure)
    {
        _handler.Respond((HttpStatusCode)status, "[\"conteudo-privado\"]");
        var ex = await Assert.ThrowsAsync<AiClientException>(() => Gateway().CompleteAsync(Request(), default));
        ex.Kind.Should().Be(failure);
        _log.Messages.Should().NotContain(m => m.Contains("conteudo-privado") || m.Contains(Key));
    }

    [Fact]
    public async Task PropagatesCancellation()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Gateway().CompleteAsync(Request(), new CancellationToken(true)));
        _handler.Request.Should().BeNull();
    }
}
