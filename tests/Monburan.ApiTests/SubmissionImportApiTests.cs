using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Monburan.Core.DTOs.Request;
using Monburan.Core.DTOs.Response;
using Monburan.Core.Enums;
using Monburan.Core.Interfaces.Services;
using Monburan.Core.Interfaces.Storage;
using Monburan.Web.Data;
using Monburan.Web.Models;
using Monburan.Web.Services;
using SkiaSharp;

namespace Monburan.ApiTests;

public sealed class SubmissionImportApiTests(MonburanApiFactory factory) : IClassFixture<MonburanApiFactory>
{
    private const string Api = "/api/v1/imports/job-submissions";

    [Fact]
    public async Task PrivateImageRequiresFlagOwnerAndSeparateModerator()
    {
        using var scope = factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var flags = services.GetRequiredService<FeatureFlagAdminService>();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"{Api}/{Guid.NewGuid()}")).StatusCode);
        using var sender = await NewClientAsync(services, false);
        using var other = await NewClientAsync(services, false);
        using var moderator = await NewClientAsync(services, true);
        var key = Guid.NewGuid().ToString("N");
        sender.DefaultRequestHeaders.Add("Idempotency-Key", key);
        other.DefaultRequestHeaders.Add("Idempotency-Key", key);
        moderator.DefaultRequestHeaders.Add("Idempotency-Key", key);
        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(sender, [1])).StatusCode);
        var enabled = await flags.SaveFlagAsync(new FeatureFlagInput(null, "importacao-privada-vagas",
            "Teste isolado", true, [], null), new AdminActor(Guid.NewGuid().ToString(), "test@example.invalid"));
        Assert.Equal(EResultStatus.Success, enabled.Status);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await UploadAsync(sender, [137, 80, 78, 71, 13, 10, 26, 10])).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await sender.GetAsync($"{Api}/{Guid.Empty}")).StatusCode);
        using var bitmap = new SKBitmap(2, 2);
        bitmap.Erase(SKColors.Orange);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var upload = await UploadAsync(sender, png.ToArray());
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var receipt = await upload.Content.ReadFromJsonAsync<UploadReceipt>();
        Assert.NotNull(receipt);
        await using var db = await services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        var row = await db.SubmissionUploads.SingleAsync(x => x.Id == receipt.UploadId);
        try
        {
            var body = new ImportSubmissionRequest("origem-interna", [new(receipt.UploadId, receipt.Digest, receipt.Type)]);
            Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(Api, body)).StatusCode);
            using var created = await sender.PostAsJsonAsync(Api, body);
            Assert.Equal(HttpStatusCode.Accepted, created.StatusCode);
            var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
            var path = $"{Api}/{id}";
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await sender.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await sender.PostAsJsonAsync(path + "/review",
                new { version = 0, decision = "approved" })).StatusCode);
            using var prepared = await moderator.PutAsJsonAsync(path + "/preparation", new
            {
                version = 0, title = "Vaga confirmada", description = "Descrição confirmada",
                sourceName = "Origem pública", companyName = "Empresa", channel = "ExternalUrl",
                applicationUrl = "https://example.invalid/job", expirationDate = DateTimeOffset.UtcNow.AddDays(1)
            });
            Assert.Equal(HttpStatusCode.OK, prepared.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await moderator.PostAsJsonAsync(path + "/review",
                new { version = 1, decision = "approved", unexpected = true })).StatusCode);
            using var review = await moderator.PostAsJsonAsync(path + "/review", new { version = 1, decision = "approved" });
            Assert.Equal(HttpStatusCode.OK, review.StatusCode);
            Assert.Equal("approved", (await review.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
            var status = await sender.GetFromJsonAsync<JsonElement>(path);
            Assert.False(status.GetProperty("requiresReview").GetBoolean());
            Assert.NotEqual(Guid.Empty, status.GetProperty("jobId").GetGuid());

            // O token continua válido, mas a autorização do moderador foi retirada.
            var actor = (await db.SubmissionReviews.SingleAsync(x => x.SubmissionId == Monburan.Core.ValueObjects.Id.Create(id))).ActorId;
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(actor.ToString());
            Assert.True((await users.RemoveFromRoleAsync(user!, "Admin")).Succeeded);
            Assert.Equal(HttpStatusCode.NotFound, (await moderator.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await moderator.PostAsJsonAsync(path + "/review",
                new { version = 1, decision = "approved" })).StatusCode);
        }
        finally
        {
            await services.GetRequiredService<IEvidenceStorage>().DeleteAsync(row.StorageKey);
        }
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, byte[] bytes)
    {
        using var form = new MultipartFormDataContent();
        var image = new ByteArrayContent(bytes);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(image, "file", "image.png");
        return await client.PostAsync(Api + "/evidence", form);
    }

    private async Task<HttpClient> NewClientAsync(IServiceProvider services, bool admin)
    {
        var client = factory.CreateClient();
        var email = $"import-{Guid.NewGuid():N}@example.com";
        var password = $"Teste-{Guid.NewGuid():N}1!";
        using var registration = await client.PostAsJsonAsync("/api/auth/register", new
        {
            accountType = "candidate", name = "Teste M03", email, password, confirmPassword = password
        });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        if (admin)
        {
            var users = services.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByEmailAsync(email);
            Assert.True((await users.AddToRoleAsync(user!, "Admin")).Succeeded);
        }
        using var login = await client.PostAsJsonAsync("/api/auth/login", new UserLoginRequest { Email = email, Password = password });
        var response = await login.Content.ReadFromJsonAsync<UserLoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", response!.AccessToken);
        return client;
    }
}
