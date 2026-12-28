using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Monburan.Core.Enums;
using Monburan.Web.Data;

namespace Monburan.Web.Services;

public sealed class ConsentedJobs(
    IConfiguration config, IHttpClientFactory clients, IDataProtectionProvider protection,
    ApplicationDbContext db, IntegrationTokenService tokens, TimeProvider clock)
{
    private const string Service = "X-HiMarshall-Service";
    private const string Consent = "X-Consent-Id";
    private const string Proof = "X-Consent-Proof";
    private const string Scope = IntegrationTokenService.ConsentScope;
    private sealed record Grant(bool Active, int ConsentVersion, string? SubjectRef, DateTimeOffset ExpiresAt);

    public static bool Requested(HttpRequest request) =>
        request.Headers.ContainsKey(Consent) || request.Headers.ContainsKey(Service) || request.Headers.ContainsKey(Proof)
        || request.Query.ContainsKey("cursor") || request.Query.ContainsKey("limit");

    public bool Authenticated(HttpRequest request) =>
        config["HiMarshall:JobsKey"] is { Length: >= 32 } key &&
        key != config["HiMarshall:IntrospectionKey"] &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key),
            Encoding.UTF8.GetBytes(request.Headers[Service].ToString()));

    private static bool Origin(string? url, out Uri origin) =>
        Uri.TryCreate(url, UriKind.Absolute, out origin!) && origin.UserInfo.Length == 0 &&
        origin.PathAndQuery == "/" && origin.Fragment.Length == 0 &&
        (origin.Scheme == "https" || (origin.Scheme == "http" && origin.IsLoopback));

    private static IResult Denied() => Results.Problem(statusCode: 403, title: "Consentimento inválido.");
    private static IResult Unavailable() => Results.Problem(statusCode: 503, title: "Integração indisponível.");

    public async Task<IResult> ReadAsync(HttpRequest request, string token, CancellationToken cancellationToken)
    {
        if (!Guid.TryParseExact(request.Headers[Consent], "D", out var id) || id == Guid.Empty ||
            request.Headers[Proof].ToString() is not { Length: > 0 and <= 2048 } proof)
            return Denied();

        var query = request.Query;
        var limit = 25;
        if (query.Keys.Any(k => k is not ("cursor" or "limit")) ||
            (query.ContainsKey("limit") && (!int.TryParse(query["limit"], out limit) || limit is < 1 or > 100)))
            return Results.Problem(statusCode: 400);

        if (!Origin(config["HiMarshall:BaseUrl"], out var endpoint) ||
            !Origin(config["App:PublicBaseUrl"], out var website) ||
            config["HiMarshall:IntrospectionKey"] is not { Length: >= 32 } service)
            return Unavailable();

        Grant? grant;
        try
        {
            using var client = clients.CreateClient(nameof(ConsentedJobs));
            using var check = new HttpRequestMessage(HttpMethod.Post,
                new Uri(endpoint, $"/api/v1/integrations/monburan/consents/{id:D}/introspect"))
            {
                Content = JsonContent.Create(new { scope = Scope })
            };
            check.Headers.Authorization = new AuthenticationHeaderValue("Bearer", service);
            check.Headers.Add(Proof, proof);
            using var response = await client.SendAsync(check, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests) return Results.Problem(statusCode: 429);
            if (response.StatusCode != HttpStatusCode.OK) return Unavailable();
            grant = await response.Content.ReadFromJsonAsync<Grant>(cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return Unavailable(); }
        catch (Exception e) when (e is HttpRequestException or JsonException or FormatException or IOException)
        {
            return Unavailable();
        }

        // A referência é específica deste protocolo. Não é o hash armazenado em IntegrationTokens.
        var subject = IntegrationTokenService.Hash("hi-mo/jobs.read/v1:" + token);
        if (grant is not { Active: true, ConsentVersion: > 0 } || grant.SubjectRef != subject ||
            grant.ExpiresAt <= clock.GetUtcNow()) return Denied();

        var cursor = protection.CreateProtector($"HI-MO.v1:{id:D}:{subject}:{grant.ConsentVersion}:{limit}")
            .ToTimeLimitedDataProtector();
        var offset = 0;
        if (query.ContainsKey("cursor"))
        {
            try
            {
                var value = query["cursor"].ToString();
                if (value.Length is 0 or > 512 || !int.TryParse(cursor.Unprotect(value), out offset) || offset < 1)
                    return Results.Problem(statusCode: 400);
            }
            catch (CryptographicException) { return Results.Problem(statusCode: 400); }
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var rows = await db.Jobs.AsNoTracking()
            .Where(j => !j.IsDeleted && j.Status == EJobStatus.Active && j.ExpirationDate > now &&
                j.Location != null && j.Location.Country != null && j.Location.Country.Trim() != "" &&
                j.Location.Country.Trim().ToUpper() != "BR")
            .OrderByDescending(j => j.PublishedAt ?? j.CreatedAt).ThenBy(j => j.Id)
            .Skip(offset).Take(limit + 1)
            .Select(j => new { j.Id, j.Title, j.Location!.Country, j.Location.City, j.Location.IsRemote, j.ExpirationDate })
            .ToListAsync(cancellationToken);

        if (await tokens.FindActiveAsync(token, cancellationToken) is null || grant.ExpiresAt <= clock.GetUtcNow())
            return Denied();

        var jobs = rows.Take(limit).Select(row => new
        {
            id = row.Id.Value.ToString("D"),
            title = Short(row.Title),
            location = Short(row.IsRemote ? "Remoto" : string.IsNullOrWhiteSpace(row.City)
                ? row.Country : $"{row.City}, {row.Country}"),
            detailUrl = new Uri(website, $"/jobs/{row.Id.Value:D}"),
            expiresAt = DateTime.SpecifyKind(row.ExpirationDate, DateTimeKind.Utc)
        });
        var nextCursor = rows.Count > limit
            ? cursor.Protect((offset + limit).ToString(), TimeSpan.FromMinutes(10)) : null;
        return Results.Ok(new { jobs, nextCursor });
    }

    private static string Short(string value) =>
        value.Length <= 128 ? value : value[..(char.IsHighSurrogate(value[127]) ? 127 : 128)];
}
