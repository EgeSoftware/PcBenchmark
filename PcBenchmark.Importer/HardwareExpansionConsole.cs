using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Import;
using PcBenchmark.Infrastructure.Services;

internal static class HardwareExpansionConsole
{
    public static async Task<int> RunAsync(string[] args)
    {
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
        try
        {
            var values = new Dictionary<string, string>();
            for (var i = 1; i < args.Length; i++)
                if ((args[i] is "--manifest" or "--report") && i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                { if (!values.TryAdd(args[i], args[++i])) throw new ArgumentException("Repeated argument."); }
                else throw new ArgumentException("Only --manifest and --report are available; no product import/publication/migration command exists in stage 8.");
            if (!values.TryGetValue("--manifest", out var manifest)) throw new ArgumentException("--manifest required.");
            var options = new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
            var inputs = JsonSerializer.Deserialize<ExpansionInput[]>(await File.ReadAllTextAsync(manifest, cancellation.Token), options) ?? throw new InvalidDataException("Expected input array.");
            if (inputs.Length is < 1 or > 20) throw new InvalidDataException("Expected 1..20 local snapshots.");
            var output = Path.GetFullPath(values.GetValueOrDefault("--report", "outputs/hardware-stage8"));
            foreach (var input in inputs)
            {
                var sourceDir = Path.GetFullPath(Directory.Exists(input.Path) ? input.Path : Path.GetDirectoryName(Path.GetFullPath(input.Path))!).TrimEnd(Path.DirectorySeparatorChar);
                if (output.Equals(sourceDir, StringComparison.OrdinalIgnoreCase) || output.StartsWith(sourceDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Reports must be outside snapshot directories.");
            }
            var datasets = new List<PcBenchmark.Core.Services.ExpansionDataset>();
            foreach (var input in inputs) datasets.Add(await HardwareExpansionDatasetReader.ReadAsync(input, cancellation.Token));
            var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
            var builder = new ConfigurationBuilder();
            if (environment.Equals("Development", StringComparison.OrdinalIgnoreCase)) builder.AddUserSecrets<Program>(optional: true);
            var connection = builder.AddEnvironmentVariables().Build().GetConnectionString("PcBenchmark");
            if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Existing secure SQL connection required.");
            var cs = new SqlConnectionStringBuilder(connection) { ApplicationIntent = ApplicationIntent.ReadOnly };
            if (cs.InitialCatalog != "PcBenchmark" || cs.DataSource.ToLowerInvariant() is not ("localhost" or "." or "(local)" or "127.0.0.1"))
                throw new InvalidOperationException("Stage-8 analysis targets local PcBenchmark only.");
            await using var db = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>()
                .UseSqlServer(cs.ConnectionString, s => s.CommandTimeout(120)).AddInterceptors(new SelectOnlyCommandInterceptor())
                .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);
            var report = await new HardwareExpansionImportService(db).DryRunAsync(datasets, cancellation.Token);
            Directory.CreateDirectory(output);
            var file = Path.Combine(output, "hardware-expansion-dry-run.json");
            await File.WriteAllTextAsync(file, JsonSerializer.Serialize(report, options), cancellation.Token);
            Console.WriteLine(JsonSerializer.Serialize(new { report.DatabaseUnchanged, report.SavedRows, report.Before.HardwareCount,
                report.Before.BenchmarkCount, report.Before.PublishedCount, report.Before.Categories,
                Sources = report.Sources.Select(s => new { s.SourceKey, s.ProductCounts, s.ImportAllowed, s.ExactMatch, s.ReviewRequired, s.NotFound }), Report = file }, options));
            return report.DatabaseUnchanged ? 0 : 1;
        }
        catch (OperationCanceledException) { Console.Error.WriteLine("Read-only analysis cancelled."); return 130; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or InvalidDataException or JsonException)
        { Console.Error.WriteLine(ex.Message); return 2; }
        catch (Exception ex) { Console.Error.WriteLine($"Hardware analysis failed ({ex.GetType().Name}). Check local snapshots and secure SQL access; no SQL writes available."); return 1; }
    }
}
