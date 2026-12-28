using System.Net;
using System.Net.Http.Json;
using System.Text;

using FluentAssertions;

using Microsoft.Extensions.DependencyInjection;

using Monburan.Core.DTOs.Request;
using Monburan.Core.DTOs.Response;
using Monburan.Core.Enums;
using Monburan.Core.Interfaces.Services;
using Monburan.Core.UseCases.Jobs;
using Monburan.Mobile.Shared.Api;
using Monburan.Mobile.Shared.Auth;

namespace Monburan.ApiTests;

/// <summary>
/// Contrato real entre o app (Monburan.Mobile.Shared) e a API: os clientes tipados do app
/// conversam com o servidor de teste, validando rota, verbo e desserialização dos DTOs —
/// contrato quebrado silencioso só aparece assim, não lendo código.
/// </summary>
public class MobileClientContractTests : IClassFixture<MonburanApiFactory>
{
    private const string CandidateEmail = "joao.silva@email.com";
    private const string AdvertiserEmail = "contato@techsolutions.com";
    private const string Password = "Monburan123";

    private readonly MonburanApiFactory _factory;

    public MobileClientContractTests(MonburanApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Candidate_Journey_ThroughMobileClients_DeserializesEveryContract()
    {
        var published = await PublishJobAsync("Vaga do contrato mobile");

        var app = MobileApp.Create(_factory);
        await app.SignInAsync(CandidateEmail);

        app.Auth.IsAuthenticated.Should().BeTrue();
        app.Auth.CurrentCandidate!.Email.Should().Be(CandidateEmail);

        var jobs = await app.Api.GetJobsAsync(new ListJobsRequest { Page = 1, Size = 100, SortDescending = true });
        jobs.Jobs.Should().OnlyContain(j => j.Status == "Active", "a listagem pública só traz vagas ativas");
        var target = jobs.Jobs.Single(j => j.Id == published.Id);

        var mine = await app.Api.GetMyApplicationsAsync();
        mine.Should().OnlyContain(a => a.CandidateId == app.Auth.CurrentCandidate.Id);

        var detail = await app.Api.GetJobAsync(target.Id);
        detail.Title.Should().Be(target.Title);

        var created = await app.Api.ApplyAsync(target.Id, "Candidatura pelo app");
        created.JobId.Should().Be(target.Id);
        created.Status.Should().Be("Sent");

        (await app.Api.GetMyApplicationsAsync()).Should().Contain(a => a.JobId == target.Id);

        var duplicate = async () => await app.Api.ApplyAsync(target.Id);
        var error = (await duplicate.Should().ThrowAsync<ApiException>()).Which;
        error.StatusCode.Should().Be(HttpStatusCode.Conflict);
        error.Message.Should().Contain("já se candidatou");
    }

    [Fact]
    public async Task Resumes_CreateUploadAndDelete_ThroughMobileClient()
    {
        var app = MobileApp.Create(_factory);
        await app.SignInAsync("maria.santos@email.com");

        var created = await app.Api.CreateResumeAsync(new CreateResumeRequest
        {
            Title = "Currículo criado pelo app",
            Summary = "Resumo de teste do contrato mobile.",
            IsActive = false
        });
        created.Title.Should().Be("Currículo criado pelo app");

        (await app.Api.GetMyResumesAsync()).Should().Contain(r => r.Id == created.Id);
        (await app.Api.GetResumeAsync(created.Id)).Id.Should().Be(created.Id);

        await using var pdf = new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.7\n% conteúdo de teste"));
        var upload = await app.Api.UploadPdfAsync(pdf, "curriculo.pdf");
        upload.FileUrl.Should().StartWith("/uploads/").And.EndWith(".pdf");

        await app.Api.DeleteResumeAsync(created.Id);
        (await app.Api.GetMyResumesAsync()).Should().NotContain(r => r.Id == created.Id);
    }

    [Fact]
    public async Task ResumeTranslation_ThroughMobileClient_NeverChangesTheBaseResume()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var admin = scope.ServiceProvider.GetRequiredService<Monburan.Web.Services.FeatureFlagAdminService>();
            if ((await admin.ListFlagsAsync()).All(flag => flag.Name != "carreira-internacional"))
                await admin.SaveFlagAsync(new Monburan.Web.Services.FeatureFlagInput(null, "carreira-internacional", "Carreira internacional", true, [], null),
                    new Monburan.Core.Interfaces.Services.AdminActor(Guid.NewGuid().ToString(), "admin@monburan.com.br"));
        }
        var ai = _factory.Services.GetRequiredService<FakeAiTextClient>();
        ai.Reset();
        ai.Responder = _ => new Monburan.Core.Interfaces.Services.AiCompletion("""{"title":"Dependienta"}""", "modelo-de-teste", 1, 1);

        var app = MobileApp.Create(_factory);
        await app.SignInAsync(CandidateEmail);
        var resume = await app.Api.CreateResumeAsync(new CreateResumeRequest { Title = "Atendente pelo app", Summary = "Resumo" });

        var variant = await app.Api.CreateResumeVariantAsync(resume.Id, "es-ES");
        (await app.Api.GetResumeVariantsAsync(resume.Id)).Should().ContainSingle(v => v.Id == variant.Id);

        variant = await app.Api.UpdateResumeVariantAsync(variant.Id, new Dictionary<string, string> { ["summary"] = "Resumen" });
        variant.Overrides.Should().ContainKey("summary");

        variant = await app.Api.GenerateVariantSuggestionsAsync(variant.Id);
        variant.HasPendingSuggestions.Should().BeTrue();
        (await app.Api.GetResumeVariantPreviewAsync(variant.Id)).PendingSuggestions.Should().ContainKey("title");

        variant = await app.Api.ResolveVariantSuggestionsAsync(variant.Id, accept: true);
        (await app.Api.GetResumeVariantPreviewAsync(variant.Id)).Title.Should().Be("Dependienta");
        (await app.Api.GetResumeAsync(resume.Id)).Title.Should().Be("Atendente pelo app");

        await app.Api.DeleteResumeVariantAsync(variant.Id);
        (await app.Api.GetResumeVariantsAsync(resume.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task Profile_GetAndUpdate_ThroughMobileClient()
    {
        var app = MobileApp.Create(_factory);
        await app.SignInAsync(CandidateEmail);

        var profile = await app.Api.GetMyCandidateAsync();
        var updated = await app.Api.UpdateMyCandidateAsync(new UpdateCandidateRequest
        {
            Id = profile.Id,
            Name = profile.Name,
            Phone = "(11) 98888-7777",
            DateOfBirth = profile.DateOfBirth,
            LinkedIn = profile.LinkedIn
        });

        updated.Id.Should().Be(profile.Id);
        updated.Phone.Should().Be("(11) 98888-7777");
    }

    [Fact]
    public async Task StatusChange_CreatesInAppNotification_ForCandidate()
    {
        // Candidata-se a uma vaga nova da Tech Solutions e a empresa seleciona pela API
        var job = await PublishJobAsync("Vaga para notificação de status");
        var candidate = MobileApp.Create(_factory);
        await candidate.SignInAsync(CandidateEmail);
        var application = await candidate.Api.ApplyAsync(job.Id, "Quero participar");

        var advertiser = MobileApp.Create(_factory);
        await advertiser.SignInWithSessionOnlyAsync(AdvertiserEmail);
        var updatedApplication = await advertiser.Api.UpdateApplicationStatusAsync(application.Id, EApplicationStatus.Selected);
        updatedApplication.Status.Should().Be("Selected");

        var notifications = await candidate.Api.GetMyNotificationsAsync();
        notifications.Should().Contain(n => n.Title == "Você foi selecionado(a)!" && n.Message.Contains(job.Title));

        (await candidate.Api.GetUnreadCountAsync()).Should().BeGreaterThan(0);
        await candidate.Api.MarkAllNotificationsAsReadAsync();
        (await candidate.Api.GetUnreadCountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task JobStatus_PutThroughMobileClient_ClosesTheJob_AndConflictKeepsTheServerReason()
    {
        await EnableJobStatusApiForRecruitersAsync();
        var job = await PublishJobAsync("Vaga encerrada pelo app");
        var advertiser = MobileApp.Create(_factory);
        await advertiser.SignInWithSessionOnlyAsync(AdvertiserEmail);

        var closed = await advertiser.Api.UpdateJobStatusAsync(job.Id, EJobStatus.Closed);

        closed.Status.Should().Be("Closed");
        var publicJobs = await advertiser.Api.GetJobsAsync(new ListJobsRequest { Page = 1, Size = 100 });
        publicJobs.Jobs.Should().NotContain(item => item.Id == job.Id, "vaga encerrada some da busca aplicável");

        var again = async () => await advertiser.Api.UpdateJobStatusAsync(job.Id, EJobStatus.Active);
        var error = (await again.Should().ThrowAsync<ApiException>()).Which;
        error.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        error.Message.Should().Contain("reativada");
    }

    [Fact]
    public async Task ExpiredAccessToken_IsRenewedWithRefreshToken_AndRequestRetried()
    {
        var app = MobileApp.Create(_factory);
        var tokens = await app.AuthApi.LoginAsync(CandidateEmail, Password);

        // Access token inválido + refresh válido: o handler recebe 401, renova e repete 1×
        await app.Tokens.SetSessionAsync(new AuthSession("token-invalido", tokens.RefreshToken));

        var profile = await app.Api.GetMyCandidateAsync();

        profile.Email.Should().Be(CandidateEmail);
        var session = await app.Tokens.GetSessionAsync();
        session!.AccessToken.Should().NotBe("token-invalido");
    }

    [Fact]
    public async Task RejectedRefreshToken_ClearsSession_AndRaisesSessionExpired()
    {
        var app = MobileApp.Create(_factory);
        var expired = false;
        app.Tokens.SessionExpired += () => expired = true;
        await app.Tokens.SetSessionAsync(new AuthSession("token-invalido", "refresh-invalido"));

        var call = async () => await app.Api.GetMyCandidateAsync();

        var error = (await call.Should().ThrowAsync<ApiException>()).Which;
        error.IsUnauthorized.Should().BeTrue();
        error.Message.Should().NotContain("Unauthorized");
        expired.Should().BeTrue("o app volta para o login quando a renovação é rejeitada");
        (await app.Tokens.GetSessionAsync()).Should().BeNull();
    }

    [Fact]
    public async Task DeleteAccount_ThroughMobileClient_ChecksThePassword_ThenDeletes()
    {
        var app = MobileApp.Create(_factory);
        var email = $"exclui-app-{Guid.NewGuid():N}@teste.com";
        var registered = await app.AuthApi.RegisterAsync(new RegisterRequest
        {
            AccountType = "candidate",
            Name = "Pessoa do App",
            Email = email,
            Password = Password,
            ConfirmPassword = Password
        });
        await app.Auth.SignInAsync(registered);

        var wrong = async () => await app.Api.DeleteMyAccountAsync("senha-errada");
        var error = (await wrong.Should().ThrowAsync<ApiException>()).Which;
        error.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        error.FieldError("password").Should().Be("Senha incorreta.");

        await app.Api.DeleteMyAccountAsync(Password);

        var login = async () => await app.AuthApi.LoginAsync(email, Password);
        await login.Should().ThrowAsync<ApiException>();
    }

    [Fact]
    public async Task Register_WithWeakPassword_ReturnsPortugueseMessages()
    {
        var app = MobileApp.Create(_factory);

        var register = async () => await app.AuthApi.RegisterAsync(new RegisterRequest
        {
            AccountType = "candidate",
            Name = "Pessoa Teste",
            Email = $"fraca-{Guid.NewGuid():N}@teste.com",
            Password = "palavrasolta",
            ConfirmPassword = "palavrasolta"
        });

        var error = (await register.Should().ThrowAsync<ApiException>()).Which;
        error.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        error.Message.Should().Contain("número").And.Contain("maiúscula");
        error.Message.Should().NotContainAny("Passwords must", "One or more validation errors");
    }

    [Fact]
    public async Task Login_WithWrongCredentials_CarriesTheServerReason()
    {
        var app = MobileApp.Create(_factory);

        var login = async () => await app.AuthApi.LoginAsync($"ninguem-{Guid.NewGuid():N}@teste.com", Password);

        // A tela de login mostra este texto: o mesmo canal traz "conta bloqueada" e "conta inativa"
        var error = (await login.Should().ThrowAsync<ApiException>()).Which;
        error.IsUnauthorized.Should().BeTrue();
        error.Message.Should().Be("E-mail ou senha incorretos.");
    }

    [Fact]
    public async Task FeatureFlags_ReachTheApp_AndFollowTheSignedInAccount()
    {
        var flag = "app-" + Guid.NewGuid().ToString("N")[..10];
        using (var scope = _factory.Services.CreateScope())
        {
            var admin = scope.ServiceProvider.GetRequiredService<Monburan.Web.Services.FeatureFlagAdminService>();
            await admin.SaveFlagAsync(new Monburan.Web.Services.FeatureFlagInput(null, flag, "Funcionalidade nova do app", false, ["candidato"], null),
                new Monburan.Core.Interfaces.Services.AdminActor(Guid.NewGuid().ToString(), "admin@monburan.com.br"));
        }

        var app = MobileApp.Create(_factory);
        var flags = new Monburan.Mobile.Shared.Features.FeatureFlagsState(app.Api, app.Auth);

        await flags.RefreshAsync();
        flags.IsEnabled(flag).Should().BeFalse("visitante não está no grupo candidato");

        await app.SignInAsync(CandidateEmail);
        await flags.RefreshAsync();
        flags.IsEnabled(flag).Should().BeTrue();
    }

    [Fact]
    public async Task Plans_AreReadableByMobileClient()
    {
        var app = MobileApp.Create(_factory);

        var plans = await app.Api.GetPlansAsync();

        plans.Plans.Should().Contain(p => p.Name == "Free");
        plans.CurrentSubscription.Should().BeNull("visitante sem login não tem assinatura");
    }

    [Fact]
    public async Task NonJsonResponse_BecomesApiException_InsteadOfCrashing()
    {
        // Proxy/manutenção devolvendo HTML com 200 — antes virava JsonException não tratada
        var factory = new StubHttpClientFactory(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html><body>Em manutenção</body></html>", Encoding.UTF8, "text/html")
        });
        var api = new MonburanApiClient(factory);

        var call = async () => await api.GetJobsAsync(new ListJobsRequest());

        var error = (await call.Should().ThrowAsync<ApiException>()).Which;
        error.IsNetworkError.Should().BeFalse();
        error.Message.Should().Contain("resposta inesperada");
    }

    private async Task EnableJobStatusApiForRecruitersAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<Monburan.Web.Services.FeatureFlagAdminService>();
        foreach (var feature in new[] { ChangeJobStatusUseCase.ApiStatusFeature, ChangeJobStatusUseCase.CloseJobFeature })
        {
            (await admin.SaveFlagAsync(new Monburan.Web.Services.FeatureFlagInput(null, feature, "Situação da vaga pela API", false, ["recrutador"], null),
                new AdminActor(Guid.NewGuid().ToString(), "admin@monburan.com.br"))).Status.Should().Be(EResultStatus.Success);
        }
    }

    private async Task<JobResponse> PublishJobAsync(string title)
    {
        var client = _factory.CreateClient();
        var token = await LoginAsync(client, AdvertiserEmail);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/jobs")
        {
            Content = JsonContent.Create(new CreateJobRequest
            {
                Title = title,
                Description = "Vaga publicada pelos testes de contrato do app.",
                ExpirationDate = DateTime.UtcNow.AddDays(15),
                NumberOfOpenings = 1,
                Type = "Remote",
                IsRemote = true
            })
        };
        request.Headers.Authorization = new("Bearer", token);
        var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<JobResponse>())!;
    }

    private static async Task<string> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new UserLoginRequest { Email = email, Password = Password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UserLoginResponse>())!.AccessToken;
    }

    /// <summary>Monta o grafo de serviços do app (como o MauiProgram) apontando para o TestServer.</summary>
    private sealed class MobileApp
    {
        public required TokenService Tokens { get; init; }
        public required MonburanApiClient Api { get; init; }
        public required AuthApiClient AuthApi { get; init; }
        public required AuthStateService Auth { get; init; }

        public static MobileApp Create(MonburanApiFactory factory)
        {
            var httpFactory = new TestServerHttpClientFactory(factory);
            var tokens = new TokenService(new InMemoryTokenStore(), httpFactory);
            httpFactory.Tokens = tokens;

            var api = new MonburanApiClient(httpFactory);
            return new MobileApp
            {
                Tokens = tokens,
                Api = api,
                AuthApi = new AuthApiClient(httpFactory),
                Auth = new AuthStateService(tokens, api)
            };
        }

        public async Task SignInAsync(string email)
        {
            var login = await AuthApi.LoginAsync(email, Password);
            await Auth.SignInAsync(login);
        }

        public async Task SignInWithSessionOnlyAsync(string email)
        {
            var login = await AuthApi.LoginAsync(email, Password);
            await Tokens.SetSessionAsync(new AuthSession(login.AccessToken, login.RefreshToken));
        }
    }

    private sealed class TestServerHttpClientFactory(MonburanApiFactory factory) : IHttpClientFactory
    {
        public TokenService? Tokens { get; set; }

        public HttpClient CreateClient(string name)
        {
            HttpMessageHandler handler = factory.Server.CreateHandler();
            if (name is ApiClientNames.Api or ApiClientNames.Upload)
                handler = new AuthHeaderHandler(Tokens!) { InnerHandler = handler };

            return new HttpClient(handler) { BaseAddress = factory.Server.BaseAddress };
        }
    }

    private sealed class StubHttpClientFactory(HttpResponseMessage response) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(new StubHandler(response)) { BaseAddress = new Uri("http://localhost/") };

        private sealed class StubHandler(HttpResponseMessage response) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(response);
        }
    }

    private sealed class InMemoryTokenStore : ITokenStore
    {
        private AuthSession? _session;

        public Task<AuthSession?> LoadAsync() => Task.FromResult(_session);

        public Task SaveAsync(AuthSession session)
        {
            _session = session;
            return Task.CompletedTask;
        }

        public Task ClearAsync()
        {
            _session = null;
            return Task.CompletedTask;
        }
    }
}
