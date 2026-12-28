using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Monburan.Core.Enums;
using Monburan.Core.UseCases.Migrations;
using Monburan.RecruivaMigration;
using Monburan.Web.Data;

var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web) { RespectNullableAnnotations = true };
try
{
    return await RunAsync(args, jsonOptions);
}
catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine("Artefato inválido, indisponível ou já existente. Verifique o esquema e os caminhos.");
    return 1;
}

static async Task<int> RunAsync(string[] args, JsonSerializerOptions jsonOptions)
{
    if (args.Length == 0)
        return Usage();

    if (args[0] == "apply")
    {
        var values = Pairs(args.Skip(1).ToArray());
        if (!Required(values, "--input", out var input) || !Required(values, "--output", out var output) || !Required(values, "--uploads-source", out var uploadsSource) ||
            !Required(values, "--uploads-target", out var uploadsTarget))
            return Usage("apply --input exportacao.json --uploads-source <dir> --uploads-target <dir> --output relatorio.json [--batch guid]; defina MONBURAN_MIGRATION_CONNECTION no ambiente");
        var connection = Environment.GetEnvironmentVariable("MONBURAN_MIGRATION_CONNECTION");
        if (string.IsNullOrWhiteSpace(connection)) return Usage("Defina MONBURAN_MIGRATION_CONNECTION no ambiente.");
        if (Path.GetFullPath(input) == Path.GetFullPath(output)) return Usage("A saída precisa ser diferente da exportação de entrada.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        if (File.Exists(output)) return Usage("A saída já existe; artefatos de migração são imutáveis, escolha outro arquivo.");
        var export = await ReadJson<RecruivaMigrationExport>(input);
        var dryRunResult = await new BuildRecruivaMigrationDryRunUseCase(new UploadReader(uploadsSource), values.GetValueOrDefault("--tenant")).ExecuteAsync(export);
        if (dryRunResult.Status != EResultStatus.Success || dryRunResult.Data is null)
            return Usage(dryRunResult.Message);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).Options;
        await using var context = new ApplicationDbContext(options);
        var batch = values.TryGetValue("--batch", out var batchText) && Guid.TryParse(batchText, out var parsed) ? parsed : (Guid?)null;
        var report = await RecruivaMigrationApplier.ApplyAsync(context, export, dryRunResult.Data, uploadsSource, uploadsTarget, batch);
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(report, jsonOptions) + Environment.NewLine);
        Console.WriteLine(report.Applied ? $"Corte aplicado: lote {report.BatchId}." : $"Corte bloqueado: {report.Problems.Count} problema(s); destino não alterado.");
        return report.Applied ? 0 : 2;
    }

    if (args[0] == "rollback")
    {
        var values = Pairs(args.Skip(1).ToArray());
        if (!Required(values, "--report", out var reportPath) || !Required(values, "--output", out var output))
            return Usage("rollback --report aplicacao.json --output rollback.json; defina MONBURAN_MIGRATION_CONNECTION no ambiente");
        var connection = Environment.GetEnvironmentVariable("MONBURAN_MIGRATION_CONNECTION");
        if (string.IsNullOrWhiteSpace(connection)) return Usage("Defina MONBURAN_MIGRATION_CONNECTION no ambiente.");
        if (Path.GetFullPath(reportPath) == Path.GetFullPath(output)) return Usage("A saída precisa ser diferente do relatório de aplicação.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        if (File.Exists(output)) return Usage("A saída já existe; artefatos de migração são imutáveis, escolha outro arquivo.");
        var applyReport = await ReadJson<RecruivaMigrationApplyReport>(reportPath);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).Options;
        await using var context = new ApplicationDbContext(options);
        var rollback = await RecruivaMigrationApplier.RollbackAsync(context, applyReport);
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(rollback, jsonOptions) + Environment.NewLine);
        Console.WriteLine($"Rollback executado: {rollback.RemovedCounts.Values.Sum()} registros e {rollback.RemovedFiles} arquivo(s).");
        return 0;
    }

    var dryArgs = args[0] == "dry-run" ? args[1..] : args;
    var parameters = Pairs(dryArgs);
    if (dryArgs.Length != parameters.Count * 2
        || parameters.Keys.Any(k => k is not ("--input" or "--output" or "--uploads-source" or "--tenant"))
        || !Required(parameters, "--input", out var inputFile)
        || !Required(parameters, "--output", out var outputFile)
        || (args[0] == "dry-run" && !Required(parameters, "--tenant", out _)))
        return Usage();

    var migrationExport = await ReadJson<RecruivaMigrationExport>(inputFile);
    UploadReader? reader = null;
    if (Required(parameters, "--uploads-source", out var root))
    {
        var relative = Path.GetRelativePath(root, outputFile);
        if (!Path.IsPathRooted(relative) && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            return Usage("Grave o relatório fora da raiz dos arquivos de origem.");
        reader = new UploadReader(root);
    }
    var result = await new BuildRecruivaMigrationDryRunUseCase(reader, parameters.GetValueOrDefault("--tenant"))
        .ExecuteAsync(migrationExport);
    if (result.Status != EResultStatus.Success || result.Data is null)
        return Usage(result.Message);
    await using (var outputStream = new FileStream(outputFile, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        await JsonSerializer.SerializeAsync(outputStream, result.Data, jsonOptions);
    Console.WriteLine(result.Data.CanConfirm
        ? $"Dry-run reconciliado com {result.Data.Counts.Values.Sum()} registros, versão {result.Data.Version}."
        : $"Dry-run bloqueado por {result.Data.Problems.Count} problema(s).");
    return result.Data.CanConfirm ? 0 : 2;
}

static Dictionary<string, string> Pairs(string[] args)
{
    var values = new Dictionary<string, string>(StringComparer.Ordinal);
    for (var index = 0; index + 1 < args.Length; index += 2) values[args[index]] = args[index + 1];
    return values;
}
static bool Required(Dictionary<string, string> values, string key, out string value) => values.TryGetValue(key, out value!) && !string.IsNullOrWhiteSpace(value);
static async Task<T> ReadJson<T>(string path)
{
    await using var input = File.OpenRead(path);
    return await JsonSerializer.DeserializeAsync<T>(input, new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    }) ?? throw new InvalidDataException("JSON vazio.");
}
static int Usage(string? message = null)
{
    Console.Error.WriteLine(message ?? "Uso: dotnet run --project tools/Monburan.RecruivaMigration -- dry-run --tenant default --uploads-source ./uploads --input exportacao.json --output relatorio.json");
    return 1;
}
