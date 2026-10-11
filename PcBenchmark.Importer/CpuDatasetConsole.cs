using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Import;
using PcBenchmark.Infrastructure.Services;

internal static class CpuDatasetConsole
{
    public static async Task<int> RunAsync(string[] args)
    {
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
        try
        {
            var values = new Dictionary<string, string>();
            for (var i = 1; i < args.Length; i++)
                if ((args[i] is "--dataset" or "--source-commit" or "--report") && i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                { if (!values.TryAdd(args[i], args[++i])) throw new ArgumentException("Repeated argument."); }
                else throw new ArgumentException("Dataset analysis accepts only --dataset, --source-commit and --report; import/publish flags are unavailable.");
            if (!values.TryGetValue("--dataset", out var file) || !values.TryGetValue("--source-commit", out var commit))
                throw new ArgumentException("--dataset and --source-commit are required. LICENSE and README.md must be beside the JSON.");
            var output = Path.GetFullPath(values.GetValueOrDefault("--report", "import-output/cpu-dataset-stage5a2"));
            if (Path.GetDirectoryName(Path.GetFullPath(file))!.TrimEnd(Path.DirectorySeparatorChar).Equals(output.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Report directory must differ from the source directory.");
            var snapshot = await PcBuilderCpuDatasetReader.ReadAsync(file, commit, DateTimeOffset.UtcNow, cancellation.Token);
            var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
            var builder = new ConfigurationBuilder();
            if (environment.Equals("Development", StringComparison.OrdinalIgnoreCase)) builder.AddUserSecrets<Program>(optional: true);
            var config = builder.AddEnvironmentVariables().Build();
            var connection = config.GetConnectionString("PcBenchmark");
            if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Configure the existing secure SQL connection.");
            var cs = new SqlConnectionStringBuilder(connection) { ApplicationIntent = ApplicationIntent.ReadOnly };
            await using var db = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>()
                .UseSqlServer(cs.ConnectionString, sql => sql.CommandTimeout(60)).AddInterceptors(new SelectOnlyCommandInterceptor())
                .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);
            var report = await new CpuSpecificationAnalysis(db).RunDatasetAsync(snapshot, cancellation.Token);
            var options = new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
            Directory.CreateDirectory(output);
            var reportFile = Path.Combine(output, $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss-fffffff}.cpu-dataset-dry-run.json");
            await File.WriteAllTextAsync(reportFile, JsonSerializer.Serialize(report, options), cancellation.Token);
            Console.WriteLine(JsonSerializer.Serialize(new { snapshot.TotalHardware, JsonCpus = snapshot.Cpus.Count, snapshot.CpuBrands,
                report.TotalSqlCpus, report.ExactMatch, report.ReviewRequired, report.NotFound, report.PotentialMissingFields,
                report.DatabaseUnchanged, report.SafelyImportableHardwareCount, report.ImportSupported, report.SavedRows, Report = reportFile }, options));
            return report.DatabaseUnchanged ? 0 : 1;
        }
        catch (OperationCanceledException) { Console.Error.WriteLine("CPU dataset analysis cancelled; no write operation is available."); return 130; }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException or JsonException or KeyNotFoundException or InvalidOperationException)
        { Console.Error.WriteLine(ex.Message); return 2; }
        catch (Exception ex)
        { Console.Error.WriteLine($"CPU dataset analysis failed ({ex.GetType().Name}); check local input/secure SQL access. No write operation is available."); return 1; }
    }
}
