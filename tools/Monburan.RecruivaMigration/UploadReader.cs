using System.Security.Cryptography;
using Monburan.Core.UseCases.Migrations;

namespace Monburan.RecruivaMigration;

public sealed class UploadReader(string root) : IRecruivaFileReader
{
    public async Task<RecruivaFileDigest?> ReadAsync(string sourceUrl, CancellationToken cancellationToken)
    {
        try
        {
            var path = Resolve(root, sourceUrl);
            if (path is null) return null;
            await using var stream = File.OpenRead(path);
            var hash = await SHA256.HashDataAsync(stream, cancellationToken);
            return new(Convert.ToHexString(hash).ToLowerInvariant(), stream.Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    internal static string? Resolve(string root, string sourceUrl)
    {
        const string prefix = "/uploads/";
        if (!sourceUrl.StartsWith(prefix, StringComparison.Ordinal) || !Directory.Exists(root))
            return null;
        var path = Path.GetFullPath(root);
        if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) return null;
        foreach (var segment in sourceUrl[prefix.Length..].Split('/'))
        {
            if (segment is "" or "." or ".." || segment.IndexOfAny(['\\', ':', '%', '?', '#']) >= 0)
                return null;
            path = Path.Combine(path, segment);
            if (!Path.Exists(path) || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                return null;
        }
        return File.Exists(path) ? path : null;
    }
}
