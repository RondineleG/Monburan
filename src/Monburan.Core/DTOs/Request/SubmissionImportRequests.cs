using System.Text.Json.Serialization;

namespace Monburan.Core.DTOs.Request;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ImportImage(Guid UploadId, string Digest, string Type);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ImportSubmissionRequest(string SourceRef, ImportImage[] Evidence);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PrepareSubmissionRequest(
    [property: JsonRequired] int Version, string? Note, string? Title, string? CompanyName,
    string? Description, string? SourceName, DateTimeOffset? ExpirationDate,
    string? Channel, string? ApplicationUrl, string? ApplicationContact, string? ApplicationInstructions,
    string? CboCode = null, decimal? SalaryMin = null, decimal? SalaryMax = null,
    Monburan.Core.Enums.ESalaryPeriod? SalaryPeriod = null);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReviewSubmissionRequest([property: JsonRequired] int Version, string Decision);
