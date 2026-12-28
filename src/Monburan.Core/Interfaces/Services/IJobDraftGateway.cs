namespace Monburan.Core.Interfaces.Services;

/// <summary>Perfil exclusivo para gerar rascunhos a partir de evidências de vagas.</summary>
public interface IJobDraftGateway
{
    bool IsConfigured { get; }
    Task<bool> IsEnabledAsync(CancellationToken cancellationToken);
    Task<AiCompletion> CompleteAsync(AiCompletionRequest request, CancellationToken cancellationToken);
}
