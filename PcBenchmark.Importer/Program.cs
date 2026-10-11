using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure;

return await ImportConsole.RunAsync(args);

internal static class ImportConsole
{
    internal static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Contains("--hardware-expansion-dry-run"))
        {
            if (args[0] != "--hardware-expansion-dry-run") { Console.Error.WriteLine("Hardware expansion mode must be first."); return 2; }
            return await HardwareExpansionConsole.RunAsync(args);
        }
        if (args.Contains("--storage-spec-dry-run"))
        {
            if (args[0] != "--storage-spec-dry-run") { Console.Error.WriteLine("Storage specification mode must be first."); return 2; }
            return await StorageSpecificationConsole.RunAsync(args);
        }
        if (args.Any(a => a is "--storage-publication-dry-run" or "--publish-storage-development"))
        {
            if (args[0] is not ("--storage-publication-dry-run" or "--publish-storage-development"))
            { Console.Error.WriteLine("Storage publication mode must be first and cannot be combined with an import."); return 2; }
            return await StoragePublicationConsole.RunAsync(args);
        }
        if (args.Contains("--cpu-dataset-dry-run"))
        {
            if (args[0] != "--cpu-dataset-dry-run") { Console.Error.WriteLine("--cpu-dataset-dry-run must be the first argument and cannot be combined with CSV import."); return 2; }
            return await CpuDatasetConsole.RunAsync(args);
        }
        if (args.Contains("--cpu-spec-dry-run"))
        {
            if (args[0] != "--cpu-spec-dry-run") { Console.Error.WriteLine("--cpu-spec-dry-run must be the first argument and cannot be combined with CSV import."); return 2; }
            return await CpuSpecificationConsole.RunAsync(args);
        }
        if (args.Length == 0 || args.Contains("--help"))
        {
            Console.WriteLine("PcBenchmark.Importer --dry-run|--import --input <folder> [--report <folder>] [--batch-size 1..1000] [--reviewed-identities <json-array-file>] [--publish] [--confirm-import]");
            Console.WriteLine("--import requires --confirm-import. Default publication is false. No command applies migrations.");
            Console.WriteLine("PcBenchmark.Importer --storage-spec-dry-run --manifest <local-inputs.json> [--report outputs/storage-stage6] (read-only, no network/import)");
            Console.WriteLine("PcBenchmark.Importer --hardware-expansion-dry-run --manifest <local-inputs.json> [--report outputs/hardware-stage8] (local snapshots, SELECT only, no network/import/migration)");
            Console.WriteLine("PcBenchmark.Importer --cpu-spec-dry-run [--evidence <reviewed-json>] [--report <folder>] (read-only, no network collection)");
            Console.WriteLine("PcBenchmark.Importer --cpu-dataset-dry-run --dataset <local-json> --source-commit <sha> [--report <folder>] (CPU only, read-only, no network/import)");
            Console.WriteLine("PcBenchmark.Importer --storage-publication-dry-run|--publish-storage-development --input <original-csv-folder> [--report <folder>] (only reviewed RAM/SSD/HDD/USB IsPublished changes; Development only)");
            return args.Length == 0 ? 2 : 0;
        }
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
        try
        {
            var values = new Dictionary<string, string>();
            var flags = new HashSet<string>();
            var allowedFlags = new HashSet<string> { "--dry-run", "--import", "--confirm-import", "--publish" };
            var allowedValues = new HashSet<string> { "--input", "--report", "--batch-size", "--reviewed-identities" };
            for (var i = 0; i < args.Length; i++)
            {
                if (allowedFlags.Contains(args[i]))
                { if (!flags.Add(args[i])) throw new ArgumentException("Repeated argument."); }
                else if (allowedValues.Contains(args[i]) && i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                { if (!values.TryAdd(args[i], args[++i])) throw new ArgumentException("Repeated argument."); }
                else throw new ArgumentException("Unknown or incomplete argument: " + args[i]);
            }
            if (flags.Contains("--dry-run") == flags.Contains("--import") || !values.TryGetValue("--input", out var input))
                throw new ArgumentException("Specify exactly one of --dry-run/--import and an --input folder.");
            if (flags.Contains("--import") && !flags.Contains("--confirm-import"))
                throw new ArgumentException("Real import requires explicit --confirm-import approval after reviewing dry-run and migration SQL.");
            if (flags.Contains("--dry-run") && flags.Contains("--confirm-import"))
                throw new ArgumentException("--confirm-import is only valid with --import.");
            var batch = values.TryGetValue("--batch-size", out var rawBatch) && int.TryParse(rawBatch, out var parsedBatch) ? parsedBatch : 200;
            if (values.ContainsKey("--batch-size") && !int.TryParse(rawBatch, out _)) throw new ArgumentException("Invalid batch size.");
            HashSet<string>? reviewed = null;
            if (values.TryGetValue("--reviewed-identities", out var reviewFile))
            {
                await using var reviewStream = File.OpenRead(reviewFile);
                reviewed = (await JsonSerializer.DeserializeAsync<string[]>(reviewStream, cancellationToken: cancellation.Token)
                    ?? throw new InvalidDataException("Review file must contain a JSON array of identity keys.")).ToHashSet();
                if (reviewed.Any(k => k.Length != 64 || k.Any(c => !char.IsAsciiHexDigit(c)))) throw new InvalidDataException("Invalid reviewed identity key.");
            }
            var configuration = new ConfigurationBuilder();
            var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
            if (environment.Equals("Development", StringComparison.OrdinalIgnoreCase))
                configuration.AddUserSecrets<Program>(optional: true);
            var config = configuration.AddEnvironmentVariables().Build();
            if (string.IsNullOrWhiteSpace(config.GetConnectionString("PcBenchmark")))
                throw new InvalidOperationException("Configure ConnectionStrings:PcBenchmark through Development User Secrets or ConnectionStrings__PcBenchmark.");
            var services = new ServiceCollection();
            // Suppress provider diagnostics in this console; they may disclose local connection information.
            services.AddLogging(b => b.AddConsole().AddFilter("Microsoft.EntityFrameworkCore", LogLevel.None));
            services.AddInfrastructure(config);
            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var output = Path.GetFullPath(values.GetValueOrDefault("--report", "import-output"));
            if (Path.GetFullPath(input).TrimEnd(Path.DirectorySeparatorChar).Equals(output.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Report directory must differ from the source CSV directory.");
            Directory.CreateDirectory(output);
            var stem = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff");
            var rowsPath = Path.Combine(output, $"{stem}.import-report.jsonl");
            await using var sink = new JsonLineSink(rowsPath);
            var service = scope.ServiceProvider.GetRequiredService<IHardwareCsvImportService>();
            var report = await service.RunAsync(new(input, flags.Contains("--dry-run"), batch, flags.Contains("--confirm-import"),
                flags.Contains("--publish"), reviewed), sink, cancellation.Token);
            var json = JsonSerializer.Serialize(report, JsonOptions);
            await File.WriteAllTextAsync(Path.Combine(output, $"{stem}.import-summary.json"), json, cancellation.Token);
            Console.WriteLine(json);
            Console.WriteLine($"Row mappings: {rowsPath}");
            return report.FailedBatches > 0 ? 1 : 0;
        }
        catch (OperationCanceledException) { Console.Error.WriteLine("Import cancelled. Completed atomic batches, if any, remain committed."); return 130; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or InvalidDataException or FileNotFoundException or DirectoryNotFoundException)
        { Console.Error.WriteLine(ex.Message); return 2; }
        catch (Exception ex)
        { Console.Error.WriteLine($"Import failed ({ex.GetType().Name}). Check file access and secure database configuration. Connection details are not logged."); return 1; }
    }
}

internal sealed class JsonLineSink(string path) : ICsvImportReportSink, IAsyncDisposable
{
    private readonly StreamWriter writer = new(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read,
        4096, FileOptions.Asynchronous), new UTF8Encoding(false));
    private static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() } };
    public async ValueTask WriteAsync(CsvRowReport row, CancellationToken ct) => await writer.WriteLineAsync(JsonSerializer.Serialize(row, Options).AsMemory(), ct);
    public ValueTask DisposeAsync() => writer.DisposeAsync();
}
