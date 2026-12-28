using Monburan.Core.Enums;
using Monburan.Core.Interfaces.Services;
using Monburan.Core.UseCases.Submissions;

namespace Monburan.Web.Services;

public sealed class JobDraftGateway(
    IConfiguration configuration,
    IHostEnvironment environment,
    IFeatureFlags flags,
    ICurrentPrincipalAccessor principal,
    IEnumerable<IAiProtocol> protocols) : IJobDraftGateway
{
    private const int MiB = 1024 * 1024;

    public Task<bool> IsEnabledAsync(CancellationToken cancellationToken) =>
        flags.IsEnabledAsync(ExtractJobDraftUseCase.GatewayFeature, principal.User, cancellationToken);

    public bool IsConfigured => TryGetProfile(out _, out _);

    public Task<AiCompletion> CompleteAsync(AiCompletionRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryGetProfile(out var url, out var key))
            throw new AiClientException(AiFailureKind.NotConfigured, "Perfil de visão indisponível.");

        if (request.Messages is not [{ Role: "system", Images: null }, { Role: "user", Images: { Count: > 0 and <= 4 } images }]
            || images.Any(i => i.MediaType is not ("image/jpeg" or "image/png" or "image/webp")
                || i.Data.Length is 0 or > 2 * MiB)
            || images.Sum(i => i.Data.Length) > 5 * MiB)
            throw new AiClientException(AiFailureKind.InvalidResponse, "Evidências incompatíveis com o perfil de visão.");

        var profile = new AiProviderSettings(Guid.Empty, ExtractJobDraftUseCase.GatewayProvider,
            EAiProtocol.OpenAiCompatible, url, "monburan-vision", string.Empty,
            IsEnabled: true, IsDefault: false, TimeoutSeconds: 135, MaxOutputTokens: 1200,
            Temperature: 0, SendTemperature: true, UseJsonResponseFormat: true,
            UseMaxCompletionTokens: false, SupportsVision: true);

        return protocols.Single(p => p.Protocol == profile.Protocol)
            .SendAsync(profile, key, request, cancellationToken);
    }

    // O catálogo editável de provedores não escolhe o destino da chave de aplicação.
    private bool TryGetProfile(out string url, out string key)
    {
        url = configuration["Ai:JobDraftGateway:BaseUrl"] ?? string.Empty;
        key = configuration["Ai:JobDraftGateway:ApplicationKey"] ?? string.Empty;
        if (key.Length == 0 || key.Any(c => c is < '!' or > '~')
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0
            || uri.AbsolutePath is not ("/v1" or "/v1/"))
            return false;

        url = uri.GetLeftPart(UriPartial.Path);
        return (uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && !uri.IsLoopback)
            || (environment.IsDevelopment() && uri.Scheme == Uri.UriSchemeHttp && uri.Host == "127.0.0.1");
    }
}
