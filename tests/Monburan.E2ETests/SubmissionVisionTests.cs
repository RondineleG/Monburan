using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Playwright;

namespace Monburan.E2ETests;

public sealed class SubmissionVisionTests(PlaywrightFixture fixture) : E2ETestBase(fixture)
{
    private sealed class LocalVisionFactAttribute : FactAttribute
    {
        public LocalVisionFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("MO_BASE_VISION") != "1"
                && Environment.GetEnvironmentVariable("MO_GA_VISION") != "1")
                Skip = "Exige banco descartável e provedor multimodal local configurado.";
        }
    }

    [LocalVisionFact]
    public async Task IncompletePoster_RequiresReviewAndKeepsEvidenceBeforeExternalPublication()
    {
        Assert.True(new Uri(BaseUrl).IsLoopback);
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(BaseUrl)
        };
        var email = $"lab-{Guid.NewGuid():N}@example.com";
        using var registration = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email, name = "Teste de imagem", accountType = "candidate",
            password = TestPassword, confirmPassword = TestPassword
        });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = TestPassword });
        var session = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            session.GetProperty("accessToken").GetString());

        // Um anúncio sem prazo ou contato. A empresa só aparece na imagem.
        await Page.SetContentAsync("""
            <article style="font:32px Arial;background:white;width:690px;padding:28px">
                <strong>VAGA DE ANALISTA DE TESTES</strong>
                <p>Empresa: Orion Azul</p><p>Local: Curitiba - PR</p>
                <p>Atividade: testar sistemas e relatar erros.</p>
            </article>
            """);
        var bytes = await Page.Locator("article").ScreenshotAsync();
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "teste.png");
        const string api = "/api/v1/imports/job-submissions";
        using var upload = await client.PostAsync(api + "/evidence", form);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var image = await upload.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var source = Guid.NewGuid().ToString("N");
        using var imported = await client.PostAsJsonAsync(api, new
        {
            sourceRef = source, evidence = new[] { new
            {
                uploadId = image.GetProperty("uploadId"), type = image.GetProperty("type"),
                digest = image.GetProperty("digest")
            } }
        });
        Assert.Equal(HttpStatusCode.Accepted, imported.StatusCode);
        var id = (await imported.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        Assert.True(await TryLoginAsync("admin@monburan.com.br", TestPassword));
        await GotoAsync("/admin/sugestoes");
        await WaitForBlazorAsync();
        await Page.GetByTestId("admin-submissions-queue").GetByRole(AriaRole.Button,
            new() { Name = "Importação pendente de revisão" }).Last.ClickAsync();
        await Assertions.Expect(Page.GetByTestId("private-source")).ToContainTextAsync(source);
        var generate = Page.GetByTestId("admin-submission-ai-draft");
        await generate.ClickAsync();
        var provenance = Page.GetByTestId("admin-submission-ai-provenance");
        await Assertions.Expect(provenance).ToBeVisibleAsync(new() { Timeout = 270_000 });
        await Assertions.Expect(provenance).ToContainTextAsync("Campos que exigem revisão");
        await Assertions.Expect(provenance).Not.ToContainTextAsync("Não registrado");
        await Assertions.Expect(Page.Locator("#empresa")).ToHaveValueAsync(
            new System.Text.RegularExpressions.Regex("Orion Azul", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
        if (Environment.GetEnvironmentVariable("MO_GA_VISION") == "1")
            await Assertions.Expect(provenance).ToContainTextAsync("AiGateway / monburan-vision");
        else if (Environment.GetEnvironmentVariable("MO_GA_VISION") == "0")
            await Assertions.Expect(provenance).Not.ToContainTextAsync("AiGateway / monburan-vision");
        var stamp = await provenance.InnerTextAsync();
        await generate.ClickAsync();
        await Assertions.Expect(generate).ToBeEnabledAsync();
        Assert.Equal(stamp, await provenance.InnerTextAsync());
        var path = $"{api}/{id}";
        var pending = await client.GetFromJsonAsync<JsonElement>(path);
        Assert.True(pending.GetProperty("requiresReview").GetBoolean());
        Assert.Equal(0, pending.GetProperty("version").GetInt32());
        Assert.False(pending.TryGetProperty("jobId", out var linked) && linked.ValueKind == JsonValueKind.String);

        await Page.Locator("#titulo-importado").FillAsync("Analista de testes");
        await Page.Locator("#origem-publica").FillAsync("Anúncio autorizado");
        await Page.Locator("#prazo").FillAsync(DateTime.UtcNow.AddDays(5).ToString("yyyy-MM-dd"));
        await Page.Locator("#canal").SelectOptionAsync("ExternalUrl");
        await Page.Locator("#contato-canal").FillAsync("https://example.com/testes");
        await Page.Locator("#descricao-aprovada").FillAsync("Testar sistemas e relatar erros.");
        await Page.GetByTestId("admin-submission-decide").ClickAsync();
        await Assertions.Expect(Page.GetByTestId("admin-submission-message")).ToContainTextAsync("Decisão registrada");
        var approved = await client.GetFromJsonAsync<JsonElement>(path);
        Assert.Equal(2, approved.GetProperty("version").GetInt32());
        Assert.Equal("Approved", approved.GetProperty("status").GetString());
        Assert.NotEqual(Guid.Empty, approved.GetProperty("jobId").GetGuid());
    }
}
