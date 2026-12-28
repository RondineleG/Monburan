using System.Text.Json.Serialization;

namespace Monburan.Core.DTOs.Integrations;

public class IntegrationTokenResponse
{
    public Guid Id { get; set; }

    /// <summary>Identificador de emissão compatível com o cliente HiMarshall anterior.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? Value { get; set; }
    public string Name { get; set; } = string.Empty;
    public string[] Scopes { get; set; } = [];
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public DateTime? LastUsedAt { get; set; }

    /// <summary>Valor opaco, presente somente na resposta da criação.</summary>
    public string? Token { get; set; }
}
