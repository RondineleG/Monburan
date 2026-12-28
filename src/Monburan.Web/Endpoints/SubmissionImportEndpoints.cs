using System.Security.Claims;
using Microsoft.AspNetCore.Http.Features;
using Monburan.Core.DTOs.Request;
using Monburan.Core.Services;
using Monburan.Web.Services;

namespace Monburan.Web.Endpoints;

public static class SubmissionImportEndpoints
{
    public static void MapSubmissionImportEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/imports/job-submissions")
            .RequireAuthorization("ApiBearer")
            .RequireFeature("importacao-privada-vagas");
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            if (FeatureFlagService.UserIdOf(context.HttpContext.User) is not { } user || user == Guid.Empty)
                return Results.Problem(statusCode: 403);
            if (Guid.TryParse(context.HttpContext.Request.RouteValues["id"]?.ToString(), out var id) && id == Guid.Empty)
                return Results.NotFound();
            return await next(context);
        });
        group.MapPost("/evidence", UploadAsync);
        group.MapPost("", async (HttpContext http, ImportSubmissionRequest body, SubmissionImportService service,
            CancellationToken ct) => ToResult(await service.ImportAsync(UserId(http),
                http.Request.Headers["Idempotency-Key"].ToString(), body, ct)));
        group.MapGet("/{id:guid}", async (Guid id, HttpContext http, SubmissionImportService service,
            SubmissionModeratorAccess access, CancellationToken ct) => ToResult(await service.GetAsync(UserId(http),
                await access.CanReviewAsync(http.User, ct), id, ct)));
        group.MapPut("/{id:guid}/preparation", async (Guid id, HttpContext http, PrepareSubmissionRequest body,
            SubmissionImportService service, SubmissionModeratorAccess access, CancellationToken ct) => await access.CanReviewAsync(http.User, ct)
                ? ToResult(await service.PrepareAsync(UserId(http), id, body, ct)) : Results.Problem(statusCode: 403))
            .RequireAuthorization("AdminOnly");
        group.MapPost("/{id:guid}/review", async (Guid id, HttpContext http, ReviewSubmissionRequest body,
            SubmissionImportService service, SubmissionModeratorAccess access, CancellationToken ct) => await access.CanReviewAsync(http.User, ct)
                ? ToResult(await service.ReviewAsync(UserId(http), http.User.FindFirstValue(ClaimTypes.Email) ?? "",
                    id, http.Request.Headers["Idempotency-Key"].ToString(), body, ct)) : Results.Problem(statusCode: 403))
            .RequireAuthorization("AdminOnly");
    }

    private static Guid UserId(HttpContext http) => FeatureFlagService.UserIdOf(http.User)!.Value;

    private static async Task<IResult> UploadAsync(HttpContext http, SubmissionImportService service, CancellationToken ct)
    {
        const long limit = JobSubmissionRules.MaxEvidenceBytes + 65536;
        if (http.Request.ContentLength is null or > limit || !http.Request.HasFormContentType)
            return Results.Problem(statusCode: 400, title: "Envie uma imagem multipart de até 5 MiB.");
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
            size.MaxRequestBodySize = Math.Min(size.MaxRequestBodySize ?? limit, limit);
        IFormCollection form;
        try { form = await http.Request.ReadFormAsync(ct); }
        catch (InvalidDataException) { return Results.Problem(statusCode: 400); }
        if (form.Files.Count != 1 || form.Files[0].Length is 0 or > JobSubmissionRules.MaxEvidenceBytes)
            return Results.Problem(statusCode: 422);
        var file = form.Files[0];
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return ToResult(await service.UploadAsync(UserId(http), buffer.ToArray(), file.ContentType, ct));
    }

    private static IResult ToResult(ImportOutcome outcome) => outcome.Error is null
        ? Results.Json(outcome.Data, statusCode: outcome.Code)
        : Results.Problem(statusCode: outcome.Code, title: outcome.Error);
}
