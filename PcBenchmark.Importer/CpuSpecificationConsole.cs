using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PcBenchmark.Core.Models;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Services;

internal static class CpuSpecificationConsole
{
    public static async Task<int> RunAsync(string[] args)
    {
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
        try
        {
            var values = new Dictionary<string, string>();
            for (var i = 1; i < args.Length; i++)
                if ((args[i] == "--evidence" || args[i] == "--report") && i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                { if (!values.TryAdd(args[i], args[++i])) throw new ArgumentException("Repeated argument."); }
                else throw new ArgumentException("CPU analysis accepts only --cpu-spec-dry-run [--evidence <json>] [--report <folder>]. It cannot import or apply migrations.");
            var options = new JsonSerializerOptions { WriteIndented = true, PropertyNameCaseInsensitive = true,
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, Converters = { new JsonStringEnumConverter(allowIntegerValues: false) } };
            var manifest = new CpuEvidenceManifest([], []);
            if (values.TryGetValue("--evidence", out var path))
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length > 8 * 1024 * 1024) throw new InvalidDataException("Evidence file must exist and be at most 8 MiB.");
                await using var stream = info.OpenRead();
                manifest = await JsonSerializer.DeserializeAsync<CpuEvidenceManifest>(stream, options, cancellation.Token)
                    ?? throw new InvalidDataException("Empty evidence manifest.");
            }
            CpuSpecificationAnalysis.ValidateManifest(manifest);
            var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
            var builder = new ConfigurationBuilder();
            if (environment.Equals("Development", StringComparison.OrdinalIgnoreCase)) builder.AddUserSecrets<Program>(optional: true);
            var config = builder.AddEnvironmentVariables().Build();
            var connection = config.GetConnectionString("PcBenchmark");
            if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Configure the existing ConnectionStrings:PcBenchmark through User Secrets/environment.");
            await using var db = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>()
                .UseSqlServer(connection, sql => sql.CommandTimeout(30)).AddInterceptors(new SelectOnlyCommandInterceptor()).Options);
            var report = await new CpuSpecificationAnalysis(db).RunAsync(manifest, cancellation.Token);
            var output = Path.GetFullPath(values.GetValueOrDefault("--report", "import-output/cpu-spec-stage5a"));
            Directory.CreateDirectory(output);
            var reportFile = Path.Combine(output, $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss-fffffff}.cpu-spec-dry-run.json");
            await File.WriteAllTextAsync(reportFile, JsonSerializer.Serialize(report, options), cancellation.Token);
            Console.WriteLine(JsonSerializer.Serialize(new { report.TotalCpus, report.Brands, report.SourceFound, report.ExactMatch,
                report.ReviewRequired, report.NotFound, report.NotAssessed, report.MissingExistingFields,
                report.DatabaseUnchanged, report.Before, report.After, report.SavedRows, report.ImportSupported, Report = reportFile }, options));
            return report.DatabaseUnchanged && report.UnknownManifestHardwareIds.Count == 0 ? 0 : 1;
        }
        catch (OperationCanceledException) { Console.Error.WriteLine("CPU analysis cancelled; no writes were performed."); return 130; }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException or JsonException or FileNotFoundException)
        { Console.Error.WriteLine(ex.Message); return 2; }
        catch (Exception ex)
        { Console.Error.WriteLine($"CPU analysis failed ({ex.GetType().Name}); check secure configuration/database access. No write operation is available."); return 1; }
    }
}
