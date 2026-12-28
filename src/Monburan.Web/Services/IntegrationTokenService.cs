using System.Security.Cryptography;

using Microsoft.EntityFrameworkCore;

using Monburan.Core.Entities;
using Monburan.Core.ValueObjects;
using Monburan.Core.Interfaces.Repositories;
using Monburan.Core.Enums;

namespace Monburan.Web.Services;

/// <summary>
/// Emissão, listagem, revogação e validação de tokens opacos de integração. O segredo só existe
/// na resposta da criação/em memória; no banco fica exclusivamente o hash SHA-256.
/// </summary>
public sealed class IntegrationTokenService(IIntegrationTokenRepository repository, TimeProvider timeProvider)
{
    public const string ConsentScope = "jobs.read";
    public const string JobsScope = "jobs:read";
    public const string ReadinessScope = "readiness:read";
    private static readonly string[] AllowedScopes = [JobsScope, ReadinessScope, ConsentScope];

    public Task<IReadOnlyList<IntegrationToken>> ListAsync(Guid userId, CancellationToken cancellationToken) =>
        repository.ListByUserIdAsync(userId, cancellationToken);

    public async Task<IReadOnlyList<IntegrationToken>> ListActiveAsync(Guid userId, CancellationToken cancellationToken) =>
        (await ListAsync(userId, cancellationToken)).Where(token => token.RevokedAt is null).ToArray();

    public async Task<(IntegrationToken? Token, string? Secret, string? Error)> CreateAsync(
        Guid userId,
        Guid candidateId,
        string name,
        string[] requestedScopes,
        int expiresInDays,
        string createdBy,
        CancellationToken cancellationToken,
        Guid? requestId = null)
    {
        if (userId == Guid.Empty || candidateId == Guid.Empty || requestId == Guid.Empty)
            return (null, null, "Titular ou identificador de emissão inválido.");

        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length is 0 or > 80)
            return (null, null, "Informe um nome de 1 a 80 caracteres.");
        if (expiresInDays is < 1 or > 90)
            return (null, null, "A expiração deve ficar entre 1 e 90 dias.");

        var scopes = NormalizeScopes(requestedScopes ?? []);
        if (scopes is null)
            return (null, null, "Escopo de integração inválido.");

        if (requestId is { } key &&
            await repository.FindByRequestIdAsync(key, userId, cancellationToken) is { } replay)
            return (replay, null, null);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var secret = "mbi_" + Base64Url(RandomNumberGenerator.GetBytes(32));
        var token = new IntegrationToken
        {
            UserId = userId,
            CandidateId = candidateId,
            Name = trimmedName,
            Prefix = secret[..12],
            RequestId = requestId,
            TokenHash = Hash(secret),
            Scopes = scopes,
            ExpiresAt = now.AddDays(expiresInDays),
            TenantId = "default",
            CreatedBy = createdBy
        };
        try
        {
            var result = await repository.CreateAsync(token, cancellationToken);
            if (result.Status != EResultStatus.Success)
                return (null, null, "Não foi possível emitir o token.");
        }
        catch (DbUpdateException) when (requestId is not null)
        {
            // A restrição única decide a corrida. Nunca repetir o segredo nem devolver o token de outra conta.
            var duplicate = await repository.FindByRequestIdAsync(requestId.Value, userId, cancellationToken);
            if (duplicate is null)
                throw;
            return (duplicate, null, null);
        }
        return (token, secret, null);
    }

    public async Task<bool> RevokeAsync(Guid id, Guid userId, CancellationToken cancellationToken) =>
        id != Guid.Empty &&
        (await repository.RevokeAsync(Id.Create(id), userId, cancellationToken)).Status == EResultStatus.Success;

    public async Task<IntegrationToken?> FindActiveAsync(string? secret, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(secret) || !secret.StartsWith("mbi_", StringComparison.Ordinal))
            return null;

        var token = await repository.FindByTokenHashAsync(Hash(secret), cancellationToken);
        if (token is null || token.IsDeleted || token.RevokedAt is not null || token.ExpiresAt <= timeProvider.GetUtcNow().UtcDateTime)
            return null;
        return token;
    }

    public static string[] GrantedScopes(IntegrationToken token) => token.ScopeList;

    public Task MarkUsedAsync(IntegrationToken token, CancellationToken cancellationToken) =>
        repository.TouchLastUsedAsync(token.Id.Value, cancellationToken);

    public static string Hash(string secret) =>
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(secret))).ToLowerInvariant();

    private static string? NormalizeScopes(string[] requested)
    {
        var scopes = requested.Where(scope => !string.IsNullOrWhiteSpace(scope)).Select(scope => scope.Trim().ToLowerInvariant())
            .Where(scope => scope.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Order()
            .ToArray();
        if (scopes.Contains(ConsentScope) && scopes.Contains(JobsScope)) return null;
        return scopes.Length > 0 && scopes.All(AllowedScopes.Contains) ? string.Join(' ', scopes) : null;
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
