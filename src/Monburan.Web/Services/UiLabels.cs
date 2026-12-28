namespace Monburan.Web.Services;

/// <summary>
/// Rótulos pt-BR para valores de enum que chegam como string nos DTOs
/// (ex.: <c>JobResponse.Status = "Active"</c>). Nenhuma tela deve exibir o valor cru.
/// </summary>
public static class UiLabels
{
    public static string ApplicationStatus(string? status) => status switch
    {
        "Sent" => "Enviada",
        "Viewed" => "Visualizada",
        "Selected" => "Selecionada",
        "Rejected" => "Não selecionada",
        "Archived" => "Arquivada",
        _ => "Em análise"
    };

    /// <summary>Plural para contagens ("3 Não selecionadas"): mesmos termos do singular.</summary>
    public static string ApplicationStatusPlural(string? status) => status switch
    {
        "Sent" => "Enviadas",
        "Viewed" => "Visualizadas",
        "Selected" => "Selecionadas",
        "Rejected" => "Não selecionadas",
        "Archived" => "Arquivadas",
        _ => "Em análise"
    };

    /// <summary>Tom do selo de situação da candidatura (StatusBadge): cor nunca é o único sinal, o texto vai junto.</summary>
    public static StatusTone ApplicationStatusTone(string? status) => status switch
    {
        "Viewed" => StatusTone.Info,
        "Selected" => StatusTone.Ok,
        "Rejected" => StatusTone.Error,
        "Sent" or "Archived" => StatusTone.Neutral,
        _ => StatusTone.Brand
    };

    public static string JobStatus(string? status) => status switch
    {
        "Draft" => "Rascunho",
        "Active" => "Ativa",
        "Expired" => "Expirada",
        "Closed" => "Encerrada",
        "Hidden" => "Oculta",
        "Rejected" => "Reprovada",
        "Paused" => "Pausada",
        _ => "Indefinida"
    };

    /// <summary>Plural para contagens de vagas: "Rejected" de vaga é reprovação na moderação.</summary>
    public static string JobStatusPlural(string? status) => status switch
    {
        "Draft" => "Rascunhos",
        "Active" => "Ativas",
        "Expired" => "Expiradas",
        "Closed" => "Encerradas",
        "Hidden" => "Ocultas",
        "Rejected" => "Reprovadas",
        "Paused" => "Pausadas",
        _ => "Outras"
    };

    public static StatusTone JobStatusTone(string? status) => status switch
    {
        "Active" => StatusTone.Ok,
        "Hidden" => StatusTone.Warn,
        "Rejected" => StatusTone.Error,
        _ => StatusTone.Neutral
    };

    public static string JobType(string? type) => type switch
    {
        "Remote" => "Remoto",
        "Hybrid" => "Híbrido",
        _ => "Presencial"
    };

    /// <summary>Rótulos pt-BR do tipo de contrato (contrato compartilhado).</summary>
    public static string ContractType(string? contractType) => contractType switch
    {
        "Clt" => "CLT",
        "Pj" => "PJ",
        "Internship" => "Estágio",
        "Apprenticeship" => "Aprendiz",
        "Temporary" => "Temporário",
        "Freelance" => "Freelance",
        _ => string.Empty
    };

    /// <summary>Rótulos pt-BR do período do salário (contrato compartilhado).</summary>
    public static string SalaryPeriod(string? period) => period switch
    {
        "Hour" => "por hora",
        "Day" => "por dia",
        "Week" => "por semana",
        "Month" => "por mês",
        "Year" => "por ano",
        _ => string.Empty
    };

    /// <summary>Nome do plano para a tela: o plano básico se chama "Free" no cadastro, mas a interface é em português.</summary>
    public static string PlanName(string? name) => string.IsNullOrWhiteSpace(name) || name.Trim().Equals("Free", StringComparison.OrdinalIgnoreCase)
        ? "Gratuito"
        : name.Trim();

    public static string SubscriptionStatus(string? status) => status switch
    {
        "Active" => "Ativa",
        "Pending" => "Pendente",
        "Expired" => "Expirada",
        "Cancelled" => "Cancelada",
        _ => "Indefinida"
    };

    public static StatusTone SubscriptionStatusTone(string? status) => status switch
    {
        "Active" => StatusTone.Ok,
        "Pending" => StatusTone.Info,
        "Expired" => StatusTone.Warn,
        _ => StatusTone.Neutral
    };

    public static StatusTone AccountStatusTone(EAccountStatus status) => status switch
    {
        EAccountStatus.Active => StatusTone.Ok,
        EAccountStatus.Blocked => StatusTone.Error,
        _ => StatusTone.Warn
    };

    public static StatusTone AccountStatusTone(EAdvertiserStatus status) => status switch
    {
        EAdvertiserStatus.Active => StatusTone.Ok,
        EAdvertiserStatus.Blocked => StatusTone.Error,
        _ => StatusTone.Warn
    };

    /// <summary>Classe CSS do tom (components.css: .badge--*).</summary>
    public static string ToneClass(StatusTone tone) => tone switch
    {
        StatusTone.Info => "badge--info",
        StatusTone.Brand => "badge--brand",
        StatusTone.Ok => "badge--ok",
        StatusTone.Warn => "badge--warn",
        StatusTone.Error => "badge--er",
        _ => "badge--neutral"
    };

    public static string AccountStatus(EAccountStatus status) => status switch
    {
        EAccountStatus.Active => "Ativa",
        EAccountStatus.Blocked => "Bloqueada",
        _ => "Cadastro incompleto"
    };

    public static string AccountStatus(EAdvertiserStatus status) => status switch
    {
        EAdvertiserStatus.Active => "Ativa",
        EAdvertiserStatus.Blocked => "Bloqueada",
        _ => "Cadastro incompleto"
    };

    /// <summary>Nível de formação do currículo (<c>EEducationLevel</c>); valor desconhecido aparece como veio.</summary>
    public static string EducationLevel(string? level) => level switch
    {
        "Elementary" => "Ensino fundamental",
        "HighSchool" => "Ensino médio",
        "Technical" => "Técnico",
        "Bachelor" => "Graduação",
        "Postgraduate" => "Pós-graduação",
        "Master" => "Mestrado",
        "Doctorate" => "Doutorado",
        _ => level ?? string.Empty
    };

    /// <summary>Situação do curso (<c>EEducationStatus</c>); valor desconhecido aparece como veio.</summary>
    public static string EducationStatus(string? status) => status switch
    {
        "Ongoing" => "Em andamento",
        "Completed" => "Concluído",
        "Dropped" => "Trancado",
        "Incomplete" => "Incompleto",
        _ => status ?? string.Empty
    };

    /// <summary>Nível do idioma (<c>ELanguageLevel</c>); valor desconhecido aparece como veio.</summary>
    public static string LanguageLevel(string? level) => level switch
    {
        "Basic" => "Básico",
        "Intermediate" => "Intermediário",
        "Advanced" => "Avançado",
        "Fluent" => "Fluente",
        "Native" => "Nativo",
        _ => level ?? string.Empty
    };

    /// <summary>
    /// Símbolo da moeda do salário. Moeda sem símbolo conhecido aparece pelo código ISO ("CAD 5.000"): nunca vira
    /// "R$" por engano. Sem moeda informada vale o real (padrão do cadastro).
    /// </summary>
    public static string CurrencySymbol(string? currency) => currency?.Trim().ToUpperInvariant() switch
    {
        null or "" or "BRL" => "R$",
        "USD" => "US$",
        "EUR" => "€",
        "GBP" => "£",
        var code => code
    };

    /// <summary>Nome do país pelo código ISO de duas letras; código desconhecido aparece como veio.</summary>
    public static string CountryName(string? code) => code?.Trim().ToUpperInvariant() switch
    {
        null or "" or "BR" => "Brasil",
        "PT" => "Portugal",
        "US" => "Estados Unidos",
        "CA" => "Canadá",
        "GB" or "UK" => "Reino Unido",
        "IE" => "Irlanda",
        "DE" => "Alemanha",
        "ES" => "Espanha",
        "FR" => "França",
        "IT" => "Itália",
        "NL" => "Países Baixos",
        "AR" => "Argentina",
        "CL" => "Chile",
        "UY" => "Uruguai",
        "MX" => "México",
        "AU" => "Austrália",
        "JP" => "Japão",
        var other => other
    };

    /// <summary>Países oferecidos no cadastro de vaga (os que têm nome em <see cref="CountryName"/>).</summary>
    public static readonly IReadOnlyList<string> CountryCodes =
        ["BR", "PT", "ES", "IE", "DE", "FR", "IT", "NL", "GB", "US", "CA", "MX", "AR", "CL", "UY", "AU", "JP"];

    /// <summary>Moedas oferecidas no cadastro de vaga.</summary>
    public static readonly IReadOnlyList<(string Code, string Label)> Currencies =
    [
        ("BRL", "Real (BRL)"), ("USD", "Dólar americano (USD)"), ("EUR", "Euro (EUR)"), ("GBP", "Libra (GBP)"),
        ("CAD", "Dólar canadense (CAD)"), ("AUD", "Dólar australiano (AUD)")
    ];

    /// <summary>Lista de países por extenso ("Portugal, Espanha"); códigos sem nome conhecido aparecem como vieram.</summary>
    public static string CountryNames(string? codes) =>
        string.Join(", ", Monburan.Core.Services.InternationalJobRules.ParseCountries(codes).Select(CountryName));

    /// <summary>Resposta de sim/não que pode não ter sido informada: nulo nunca vira "não".</summary>
    public static string YesNoUnknown(bool? value, string yes, string no) => value switch
    {
        true => yes,
        false => no,
        null => "Não informado"
    };

    /// <summary>Vaga fora do Brasil (o país só é escrito quando não é o padrão).</summary>
    public static bool IsAbroad(string? countryCode) =>
        !string.IsNullOrWhiteSpace(countryCode) && !string.Equals(countryCode.Trim(), "BR", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Momentos (criação, candidatura, leitura) são gravados em UTC; a exibição usa Brasília.
    /// </summary>
    public static DateTime ToBrasilia(DateTime value)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
            _ => value
        };

        return TimeZoneInfo.ConvertTimeFromUtc(utc, BrasiliaTimeZone.Value);
    }

    /// <summary>Momento com hora, em Brasília (ex.: data da candidatura).</summary>
    public static string FormatMoment(DateTime? value) =>
        value.HasValue ? ToBrasilia(value.Value).ToString("dd/MM/yyyy HH:mm") : "—";

    /// <summary>Dia de um momento, em Brasília (ex.: "membro desde").</summary>
    public static string FormatMomentDate(DateTime? value) =>
        value.HasValue ? ToBrasilia(value.Value).ToString("dd/MM/yyyy") : "—";

    /// <summary>
    /// Data de calendário (validade da vaga, nascimento, período de experiência):
    /// exibida como foi digitada, sem conversão de fuso.
    /// </summary>
    public static string FormatDate(DateTime? value) =>
        value.HasValue ? value.Value.ToString("dd/MM/yyyy") : "—";

    private static readonly Lazy<TimeZoneInfo> BrasiliaTimeZone = new(() =>
    {
        // IANA no Linux/containers; o .NET converte para o id do Windows quando preciso
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        }
        catch (TimeZoneNotFoundException)
        {
            // Imagens sem tzdata: Brasília não tem horário de verão desde 2019
            return TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "Brasília", "Brasília");
        }
    });
}

/// <summary>Tons de selo e aviso do design system (DESIGN.md, "Cores semânticas").</summary>
public enum StatusTone
{
    Neutral,
    Info,
    Brand,
    Ok,
    Warn,
    Error
}

/// <summary>Situações com rótulo e tom conhecidos pelo StatusBadge.</summary>
public enum StatusKind
{
    Custom,
    Application,
    Job,
    Subscription
}
