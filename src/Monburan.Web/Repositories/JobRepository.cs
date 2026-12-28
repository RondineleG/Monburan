using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Monburan.Core.DTOs.Response;
using Monburan.Core.Entities;
using Monburan.Core.Enums;
using Monburan.Core.Interfaces.Repositories;
using Monburan.Core.Interfaces.Repositories.Base;
using Monburan.Core.Requests;
using Monburan.Core.ValueObjects;

namespace Monburan.Web.Repositories;

public class JobRepository : IJobRepository
{
    private readonly IDbContextFactory<ApplicationDbContext> _contextFactory;

    public JobRepository(IDbContextFactory<ApplicationDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    private static bool IsRelationalStore(ApplicationDbContext context) =>
        context.Database.IsRelational()
        && context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory";

    /// <summary>
    /// Serializa as escritas da mesma vaga no PostgreSQL. A leitura, a mudança e a numeração da revisão ficam na
    /// mesma transação; outra escrita espera o fim da primeira antes de fotografar o estado.
    /// </summary>
    private static async Task<IDbContextTransaction?> BeginJobWriteTransactionAsync(ApplicationDbContext context, Id jobId, CancellationToken cancellationToken)
    {
        if (!IsRelationalStore(context))
            return null;

        var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlAsync($"""SELECT 1 FROM "Jobs" WHERE "Id" = {jobId.Value} FOR UPDATE""", cancellationToken);
        return transaction;
    }

    private static async Task CommitAsync(IDbContextTransaction? transaction, CancellationToken cancellationToken)
    {
        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);
    }

    public async Task<RequestResult<Job>> CreateAsync(Job entity, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        AddCreation(context, entity);
        await context.SaveChangesAsync(cancellationToken);
        return RequestResult<Job>.Success(entity);
    }

    internal static void AddCreation(ApplicationDbContext context, Job entity)
    {
        entity.PublishedAt ??= entity.Status == EJobStatus.Active ? DateTime.UtcNow : null;
        context.Jobs.Add(entity);
        context.JobRevisions.Add(JobRevision.Capture(entity, 1, EJobRevisionAction.Created, entity.CreatedBy));
    }

    public async Task<RequestResult<Job>> DeleteAsync(Id id, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var job = await context.Jobs.FindAsync([id], cancellationToken);
        if (job == null)
            return RequestResult<Job>.EntityNotFound("Job", id.Value, "Vaga não encontrada.");

        job.IsDeleted = true;
        job.DeletedAt = DateTime.UtcNow;
        
        context.Jobs.Update(job);
        await context.SaveChangesAsync(cancellationToken);
        return RequestResult<Job>.Success(job);
    }

    public async Task<RequestResult<IEnumerable<Job>>> GetAllAsync(int page, int size, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var jobs = await context.Jobs
            .Include(j => j.Advertiser)
            .Where(j => !j.IsDeleted && j.Status == EJobStatus.Active && j.ExpirationDate > DateTime.UtcNow)
            .OrderByDescending(j => j.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return RequestResult<IEnumerable<Job>>.Success(jobs);
    }

    public async Task<PagedResponse<Job>> AdminSearchAsync(string? searchTerm, EJobStatus? status, Guid? advertiserId, int page, int size, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.Jobs
            .AsNoTracking()
            .Include(j => j.Advertiser)
            .Where(j => !j.IsDeleted);

        if (status.HasValue)
            query = query.Where(j => j.Status == status.Value);

        if (advertiserId.HasValue)
        {
            var advertiserKey = Id.Create(advertiserId.Value);
            query = query.Where(j => j.AdvertiserId == advertiserKey);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            // No Postgres a busca usa ILike, que aproveita o índice de trigramas; no InMemory
            // (testes de API) cai para ToLower().Contains, que o provider sabe traduzir.
            if (TextSearch.SupportsILike(context))
            {
                var pattern = TextSearch.Pattern(term);
                query = query.Where(j =>
                    EF.Functions.ILike(j.Title, pattern)
                    || (j.Category != null && EF.Functions.ILike(j.Category, pattern))
                    || (j.Advertiser != null && EF.Functions.ILike(j.Advertiser.Name, pattern)));
            }
            else
            {
                var lowered = term.ToLower();
                query = query.Where(j =>
                    j.Title.ToLower().Contains(lowered)
                    || (j.Category != null && j.Category.ToLower().Contains(lowered))
                    || (j.Advertiser != null && j.Advertiser.Name.ToLower().Contains(lowered)));
            }
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var jobs = await query
            .OrderByDescending(j => j.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return new PagedResponse<Job> { Data = jobs, TotalCount = totalCount, Page = page, Size = size };
    }

    public async Task<IReadOnlyDictionary<EJobStatus, int>> CountByStatusAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var groups = await context.Jobs
            .AsNoTracking()
            .Where(j => !j.IsDeleted)
            .GroupBy(j => j.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        return groups.ToDictionary(group => group.Status, group => group.Count);
    }

    public async Task<PagedResponse<Job>> GetAllPagedAsync(int page, int size, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.Jobs
            .Include(j => j.Advertiser)
            .Where(j => !j.IsDeleted && j.Status == EJobStatus.Active && j.ExpirationDate > DateTime.UtcNow);

        var totalCount = await query.CountAsync(cancellationToken);
        var jobs = await query
            .OrderByDescending(j => j.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return new PagedResponse<Job>
        {
            Data = jobs,
            TotalCount = totalCount,
            Page = page,
            Size = size
        };
    }

    public async Task<RequestResult<Job>> GetByIdAsync(Id id, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var job = await context.Jobs
            .Include(j => j.Advertiser)
            .FirstOrDefaultAsync(j => j.Id == id && !j.IsDeleted, cancellationToken);

        if (job == null)
            return RequestResult<Job>.EntityNotFound("Job", id.Value, "Vaga não encontrada.");

        return RequestResult<Job>.Success(job);
    }

    public async Task<RequestResult<Job>> UpdateAsync(Job entity, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await BeginJobWriteTransactionAsync(context, entity.Id, cancellationToken);

        // A vaga chega desanexada (lida em outra unidade de trabalho). Gravar com Update()
        // marcaria TODAS as colunas como modificadas, incluindo as que esta edição não
        // tocou — uma edição feita com dados antigos apagaria a moderação da administração
        // e os contadores da vaga. Por isso a gravação passa por uma cópia explícita: só
        // entram as colunas que a edição da vaga de fato controla. A situação fica fora
        // desta gravação; mudanças de ciclo de vida usam UpdateStatusAsync.
        var tracked = await context.Jobs
            .Include(job => job.Advertiser)
            .FirstOrDefaultAsync(job => job.Id == entity.Id, cancellationToken);
        if (tracked is null)
            return RequestResult<Job>.EntityNotFound("Job", entity.Id.Value, "Vaga não encontrada.");

        tracked.Title = entity.Title;
        tracked.Description = entity.Description;
        tracked.Requirements = entity.Requirements;
        tracked.Responsibilities = entity.Responsibilities;
        tracked.Benefits = entity.Benefits;
        tracked.ApplicationInstructions = entity.ApplicationInstructions;
        tracked.NumberOfOpenings = entity.NumberOfOpenings;
        tracked.Observations = entity.Observations;
        tracked.Category = entity.Category;
        tracked.Tags = entity.Tags;
        tracked.ContractType = entity.ContractType;
        tracked.ExpirationDate = entity.ExpirationDate;
        tracked.AdvertiserId = entity.AdvertiserId;

        CopyLocation(tracked.Location, entity.Location);
        CopySalary(tracked.Salary, entity.Salary);

        var relational = context.Database.IsRelational()
            && context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory";
        if (!relational && tracked.Status != EJobStatus.Closed)
            tracked.UpdatedBy = entity.UpdatedBy;

        await context.SaveChangesAsync(cancellationToken);

        if (relational)
        {
            // Vaga encerrada preserva quem a encerrou; nas demais situações a autoria acompanha a edição.
            var authorshipChanged = await context.Jobs
                .Where(job => job.Id == entity.Id && job.Status != EJobStatus.Closed)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(job => job.UpdatedBy, entity.UpdatedBy)
                    .SetProperty(job => job.UpdatedAt, DateTime.UtcNow),
                    cancellationToken);
            if (authorshipChanged > 0)
                tracked.UpdatedBy = entity.UpdatedBy;
            else
                await context.Entry(tracked).ReloadAsync(cancellationToken);
        }

        await SaveRevisionAsync(context, tracked, EJobRevisionAction.Updated, entity.UpdatedBy, cancellationToken);
        await CommitAsync(transaction, cancellationToken);
        return RequestResult<Job>.Success(tracked);
    }

    public async Task<RequestResult<Job>> UpdateStatusAsync(Job entity, EJobStatus expectedStatus, string updatedBy, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await BeginJobWriteTransactionAsync(context, entity.Id, cancellationToken);
        var tracked = await context.Jobs
            .Include(job => job.Advertiser)
            .FirstOrDefaultAsync(job => job.Id == entity.Id, cancellationToken);
        if (tracked is null)
            return RequestResult<Job>.EntityNotFound("Job", entity.Id.Value, "Vaga não encontrada.");

        var relational = context.Database.IsRelational()
            && context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory";
        if (!relational)
        {
            var changedInMemory = tracked.Status == expectedStatus;
            if (changedInMemory)
            {
                tracked.Status = entity.Status;
                tracked.PublishedAt ??= entity.Status == EJobStatus.Active ? DateTime.UtcNow : null;
                tracked.UpdatedBy = updatedBy;
                await context.SaveChangesAsync(cancellationToken);
                await SaveRevisionAsync(context, tracked, EJobRevisionAction.StatusChanged, updatedBy, cancellationToken);
            }

            return RequestResult<Job>.Success(tracked);
        }

        var now = DateTime.UtcNow;
        var changed = await context.Jobs
            .Where(job => job.Id == entity.Id && job.Status == expectedStatus)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(job => job.Status, entity.Status)
                .SetProperty(job => job.PublishedAt, job => job.PublishedAt ?? (entity.Status == EJobStatus.Active ? (DateTime?)now : null))
                .SetProperty(job => job.UpdatedBy, updatedBy)
                .SetProperty(job => job.UpdatedAt, now),
                cancellationToken);
        if (changed > 0)
        {
            tracked.Status = entity.Status;
            tracked.PublishedAt ??= entity.Status == EJobStatus.Active ? now : null;
            tracked.UpdatedBy = updatedBy;
        }
        else
        {
            await context.Entry(tracked).ReloadAsync(cancellationToken);
        }

        if (changed > 0)
            await SaveRevisionAsync(context, tracked, EJobRevisionAction.StatusChanged, updatedBy, cancellationToken);

        await CommitAsync(transaction, cancellationToken);
        return RequestResult<Job>.Success(tracked);
    }

    private static async Task SaveRevisionAsync(ApplicationDbContext context, Job job, EJobRevisionAction action, string actorId, CancellationToken cancellationToken)
    {
        // No PostgreSQL a vaga está bloqueada pela transação do fluxo chamador: nenhuma outra escrita
        // participante pode intercalar uma revisão entre a leitura do máximo e esta fotografia.
        var latest = await context.JobRevisions
            .Where(revision => revision.JobId == job.Id)
            .Select(revision => (int?)revision.Revision)
            .MaxAsync(cancellationToken);
        var revision = JobRevision.Capture(job, (latest ?? 0) + 1, action, actorId);
        context.JobRevisions.Add(revision);

        // A vaga já foi gravada pelo fluxo chamador; salvar a revisão não pode regravar
        // situação/autoria por cima de uma transição concorrente.
        context.Entry(job).State = EntityState.Unchanged;
        await context.SaveChangesAsync(cancellationToken);
    }

    // Local e salário são "owned" (tabelas próprias): só são gravados quando o valor
    // recebido é diferente do que já está no banco.

    private static bool IsStatusLocked(EJobStatus status) =>
        status is EJobStatus.Closed or EJobStatus.Hidden or EJobStatus.Rejected;

    private static void CopyLocation(JobLocation? target, JobLocation? source)
    {
        if (target is null || source is null)
            return;

        target.City = source.City;
        target.State = source.State;
        target.Country = source.Country;
        target.Type = source.Type;
        target.IsRemote = source.IsRemote;
        target.ShowAddress = source.ShowAddress;
    }

    private static void CopySalary(SalaryRange? target, SalaryRange? source)
    {
        if (target is null || source is null)
            return;

        target.Min = source.Min;
        target.Max = source.Max;
        target.Period = source.Period;
        target.Currency = source.Currency;
        target.Display = source.Display;
    }

    public async Task<IReadOnlyList<JobRevision>> ListRevisionsAsync(Id jobId, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.JobRevisions
            .AsNoTracking()
            .Where(revision => revision.JobId == jobId)
            .OrderByDescending(revision => revision.Revision)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Grava a moderação da vaga (aprovada, rejeitada ou escondida). Fica fora da
    /// atualização geral da vaga de propósito: são campos da administração, e uma edição
    /// da empresa não pode sobrescrever o que a administração gravou.
    /// </summary>
    public async Task<RequestResult<Job>> UpdateModerationAsync(Job job, CancellationToken cancellationToken = default, EJobRevisionAction revisionAction = EJobRevisionAction.Moderated, bool updateExpirationDate = true)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await BeginJobWriteTransactionAsync(context, job.Id, cancellationToken);
        var tracked = await context.Jobs.FirstOrDefaultAsync(item => item.Id == job.Id, cancellationToken);
        if (tracked is null)
            return RequestResult<Job>.EntityNotFound("Job", job.Id.Value, "Vaga não encontrada.");

        tracked.Status = job.Status;
        if (updateExpirationDate)
            tracked.ExpirationDate = job.ExpirationDate;
        tracked.Moderation ??= new ModerationInfo();
        tracked.Moderation.Status = job.Moderation!.Status;
        tracked.Moderation.Reason = job.Moderation.Reason;
        tracked.Moderation.ModeratorId = job.Moderation.ModeratorId;
        tracked.Moderation.ModerationDate = job.Moderation.ModerationDate;

        await context.SaveChangesAsync(cancellationToken);
        await SaveRevisionAsync(context, tracked, revisionAction, job.Moderation.ModeratorId ?? job.UpdatedBy, cancellationToken);
        await CommitAsync(transaction, cancellationToken);
        return RequestResult<Job>.Success(tracked);
    }

    public async Task<RequestResult<PagedResponse<Job>>> SearchPublicByAdvertiserAsync(
        Guid advertiserId, int page, int size, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var advertiserKey = Id.Create(advertiserId);
        var query = context.Jobs
            .AsNoTracking()
            .Include(job => job.Advertiser)
            .Where(job => !job.IsDeleted
                && job.AdvertiserId == advertiserKey
                && job.Status == EJobStatus.Active && job.ExpirationDate > DateTime.UtcNow);

        var totalCount = await query.CountAsync(cancellationToken);
        var jobs = await query
            .OrderByDescending(job => job.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return RequestResult<PagedResponse<Job>>.Success(new PagedResponse<Job>
        {
            Data = jobs,
            TotalCount = totalCount,
            Page = page,
            Size = size
        });
    }

    public async Task<RequestResult<PagedResponse<Job>>> SearchAsync(
        string? searchTerm = null,
        string? city = null,
        string? state = null,
        bool? isRemote = null,
        decimal? salaryMin = null,
        decimal? salaryMax = null,
        string? category = null,
        Guid? advertiserId = null,
        int page = 1,
        int size = 10,
        string? type = null,
        string? sortBy = null,
        bool? sortDescending = null,
        EContractType? contractType = null,
        ESalaryPeriod? salaryPeriod = null,
        int? publishedWithinDays = null,
        string? country = null,
        IReadOnlyCollection<string>? countries = null,
        CancellationToken cancellationToken = default, bool internationalOnly = false)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.Jobs
            .AsNoTracking()
            .Include(j => j.Advertiser)
            .Where(j => !j.IsDeleted);

        // Com advertiserId é a visão do dono (Minhas vagas, /jobs/mine): todas as situações,
        // senão vagas expiradas/pausadas somem da gestão. Sem ele, só vagas ativas (público).
        if (advertiserId.HasValue)
        {
            var advertiserKey = Id.Create(advertiserId.Value);
            query = query.Where(j => j.AdvertiserId == advertiserKey);
        }
        else
        {
            query = query.Where(j => j.Status == EJobStatus.Active && j.ExpirationDate > DateTime.UtcNow);
        }

        if (internationalOnly)
        {
            var now = DateTime.UtcNow;
            query = query.Where(job => job.ExpirationDate > now && job.Location != null
                && job.Location.Country != null && job.Location.Country.Trim() != string.Empty
                && job.Location.Country.Trim().ToUpper() != "BR");
        }

        // Filtro por busca textual (aplicado no WHERE do SQL).
        // No Postgres usa ILike, que aproveita o índice de trigramas (pg_trgm); sem ele o banco
        // fazia varredura sequencial da tabela, porque o índice comum não serve para um padrão
        // com "%" na frente. No provider InMemory dos testes de API cai para ToLower().Contains.
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            if (TextSearch.SupportsILike(context))
            {
                var pattern = TextSearch.Pattern(term);
                query = query.Where(j =>
                    EF.Functions.ILike(j.Title, pattern)
                    || EF.Functions.ILike(j.Description, pattern)
                    || (j.Category != null && EF.Functions.ILike(j.Category, pattern)));
            }
            else
            {
                var lowered = term.ToLower();
                query = query.Where(j =>
                    j.Title.ToLower().Contains(lowered)
                    || j.Description.ToLower().Contains(lowered)
                    || (j.Category != null && j.Category.ToLower().Contains(lowered)));
            }
        }

        // Filtro por cidade
        if (!string.IsNullOrWhiteSpace(city))
        {
            var cityLower = city.ToLower();
            query = query.Where(j => j.Location != null && j.Location.City != null && j.Location.City.ToLower().Contains(cityLower));
        }

        // Filtro por estado
        if (!string.IsNullOrWhiteSpace(state))
        {
            var stateUpper = state.ToUpper();
            query = query.Where(j => j.Location != null && j.Location.State == stateUpper);
        }

        // Filtro por remoto
        if (isRemote.HasValue)
        {
            query = query.Where(j => j.Location != null && j.Location.IsRemote == isRemote.Value);
        }

        // Filtro por tipo de trabalho (OnSite, Remote, Hybrid)
        if (!string.IsNullOrWhiteSpace(type))
        {
            query = query.Where(j => j.Location != null && j.Location.Type == type);
        }

        // Faixa salarial só conta quando a empresa a exibe: filtrar ou ordenar por um valor oculto revelaria a
        // posição dele (o site e a API já escondem o valor). Sem teto ("a partir de"), o valor de referência é o piso.

        // Filtro por salário mínimo: a vaga paga pelo menos esse valor
        if (salaryMin.HasValue)
        {
            // O valor informado é sempre em reais: vaga em outra moeda não é comparável sem
            // câmbio e passa no filtro em vez de sumir pelo valor de face.
            query = query.Where(j => j.Salary != null && j.Salary.Display
                && (j.Salary.Currency != "BRL" || (j.Salary.Max ?? j.Salary.Min) >= salaryMin.Value));
        }

        // Filtro por salário máximo: o piso da vaga cabe no orçamento informado
        if (salaryMax.HasValue)
        {
            query = query.Where(j => j.Salary != null && j.Salary.Display
                && (j.Salary.Currency != "BRL" || (j.Salary.Min.HasValue && j.Salary.Min <= salaryMax.Value)));
        }

        // Filtro por categoria
        if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(j => j.Category == category);
        }

        // Filtro por tipo de contratação (CLT, PJ, estágio...)
        if (contractType.HasValue)
        {
            query = query.Where(j => j.ContractType == contractType.Value);
        }

        // Filtro por período do salário (hora, dia, mês, ano)
        if (salaryPeriod.HasValue)
        {
            query = query.Where(j => j.Salary != null && j.Salary.Period == salaryPeriod.Value);
        }

        // Filtro por data de publicação: rascunho antigo conta da data em que virou vaga pública.
        if (publishedWithinDays is > 0)
        {
            var cutoff = DateTime.UtcNow.AddDays(-publishedWithinDays.Value);
            query = query.Where(j => (j.PublishedAt ?? j.CreatedAt) >= cutoff);
        }

        // Filtro por país (código ISO, ex.: ES). Case-insensitive.
        if (!string.IsNullOrWhiteSpace(country))
        {
            var countryUpper = country.Trim().ToUpperInvariant();
            query = query.Where(j => j.Location != null && j.Location.Country != null
                && j.Location.Country.Trim().ToUpper() == countryUpper);
        }

        if (countries is { Count: > 0 })
        {
            var normalized = countries.Select(code => code.Trim().ToUpperInvariant()).ToList();
            query = query.Where(j => j.Location != null && j.Location.Country != null && normalized.Contains(j.Location.Country.Trim().ToUpper()));
        }

        // Ordenação — sortBy: "publishedAt" (default/recência pública), "createdAt", "title", "salary"
        var descending = sortDescending ?? true;
        query = sortBy?.ToLowerInvariant() switch
        {
            "createdat" => descending ? query.OrderByDescending(j => j.CreatedAt) : query.OrderBy(j => j.CreatedAt),
            "title" => descending ? query.OrderByDescending(j => j.Title) : query.OrderBy(j => j.Title),
            // Vagas sem salário visível vão sempre para o fim: no PostgreSQL o NULL vem primeiro em ordem
            // decrescente, e "maior salário" listaria antes as vagas que não informam (ou ocultam) o valor.
            "salary" => descending
                ? query.OrderByDescending(j => j.Salary != null && j.Salary.Display && (j.Salary.Max ?? j.Salary.Min) != null)
                    .ThenByDescending(j => j.Salary == null || !j.Salary.Display ? null : j.Salary.Max ?? j.Salary.Min)
                : query.OrderBy(j => j.Salary == null || !j.Salary.Display || (j.Salary.Max ?? j.Salary.Min) == null)
                    .ThenBy(j => j.Salary == null || !j.Salary.Display ? null : j.Salary.Max ?? j.Salary.Min),
            _ => descending ? query.OrderByDescending(j => j.PublishedAt ?? j.CreatedAt) : query.OrderBy(j => j.PublishedAt ?? j.CreatedAt),
        };

        // Paginação com OFFSET/FETCH — TotalCount é o total filtrado, não o tamanho da página
        var totalJobs = await query.CountAsync(cancellationToken);
        var jobs = await query
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        return RequestResult<PagedResponse<Job>>.Success(new PagedResponse<Job>
        {
            Data = jobs,
            TotalCount = totalJobs,
            Page = page,
            Size = size
        });
    }

    public async Task<int> CountActiveByAdvertiserAsync(Guid advertiserId, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var advertiserKey = Id.Create(advertiserId);
        return await context.Jobs
            .AsNoTracking()
            .CountAsync(j => !j.IsDeleted && j.AdvertiserId == advertiserKey && j.Status == EJobStatus.Active, cancellationToken);
    }

    public async Task<RequestResult<IEnumerable<Job>>> ListActiveForRecommendationsAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var jobs = await ActiveRecommendationsQuery(context)
            .ToListAsync(cancellationToken);

        return RequestResult<IEnumerable<Job>>.Success(jobs);
    }

    public async Task<RequestResult<IEnumerable<Job>>> ListRecentForRecommendationsAsync(int take, IReadOnlyCollection<Id> excludedJobIds, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var query = ActiveRecommendationsQuery(context);
        if (excludedJobIds.Count > 0)
            query = query.Where(job => !excludedJobIds.Contains(job.Id));

        var jobs = await query
            .Take(take)
            .ToListAsync(cancellationToken);

        return RequestResult<IEnumerable<Job>>.Success(jobs);
    }

    private static IQueryable<Job> ActiveRecommendationsQuery(ApplicationDbContext context)
    {
        var now = DateTime.UtcNow;
        return context.Jobs
            .AsNoTracking()
            .Include(j => j.Advertiser)
            .Where(j => !j.IsDeleted && j.Status == EJobStatus.Active && j.ExpirationDate > now)
            .OrderByDescending(j => j.PublishedAt ?? j.CreatedAt);
    }

    public async Task<RequestResult<bool>> IncrementViewsAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var jobKey = Id.Create(jobId);

        // O EF InMemory (provider dos testes de API) não traduz ExecuteUpdate; no banco de verdade,
        // o incremento é atômico, feito numa instrução só
        if (context.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory")
        {
            var job = await context.Jobs.FirstOrDefaultAsync(item => item.Id == jobKey, cancellationToken);
            if (job is null)
                return RequestResult<bool>.Success(false);

            job.Counters.Views++;
            await context.SaveChangesAsync(cancellationToken);
            return RequestResult<bool>.Success(true);
        }

        var updated = await context.Jobs
            .Where(job => job.Id == jobKey)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(job => job.Counters.Views, job => job.Counters.Views + 1),
                cancellationToken);

        return RequestResult<bool>.Success(updated > 0);
    }

    /// <summary>
    /// Incrementa o contador de candidaturas de forma atômica. <c>false</c> quando a vaga não existe.
    /// Contar no código (ler, somar, gravar a vaga inteira) perdia a contagem quando duas
    /// candidaturas entravam ao mesmo tempo e ainda sobrescrevia a moderação da vaga.
    /// </summary>
    public async Task<RequestResult<bool>> IncrementApplicationsAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        await using var context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var jobKey = Id.Create(jobId);

        // O EF InMemory (provider dos testes de API) não traduz ExecuteUpdate; no banco de verdade,
        // o incremento é atômico, feito numa instrução só
        if (context.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory")
        {
            var job = await context.Jobs.FirstOrDefaultAsync(item => item.Id == jobKey, cancellationToken);
            if (job is null)
                return RequestResult<bool>.Success(false);

            job.Counters.Applications++;
            await context.SaveChangesAsync(cancellationToken);
            return RequestResult<bool>.Success(true);
        }

        var updated = await context.Jobs
            .Where(job => job.Id == jobKey)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(job => job.Counters.Applications, job => job.Counters.Applications + 1),
                cancellationToken);

        return RequestResult<bool>.Success(updated > 0);
    }
}
