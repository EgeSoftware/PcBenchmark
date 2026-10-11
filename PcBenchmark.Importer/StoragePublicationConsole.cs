using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Services;

internal static class StoragePublicationConsole
{
    public static async Task<int> RunAsync(string[] args)
    {
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };
        try
        {
            var publish = args[0] == "--publish-storage-development";
            var values = new Dictionary<string, string>();
            for (var i = 1; i < args.Length; i++)
                if ((args[i] is "--input" or "--report") && i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                { if (!values.TryAdd(args[i], args[++i])) throw new ArgumentException("Repeated argument."); }
                else throw new ArgumentException("Storage publication accepts only --input and --report.");
            if (!values.TryGetValue("--input", out var input)) throw new ArgumentException("Original four storage/RAM CSV files are required via --input.");
            var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
            if (!environment.Equals("Development", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Publication is restricted to Development.");
            var output = Path.GetFullPath(values.GetValueOrDefault("--report", "import-output/storage-stage5b"));
            if (output.TrimEnd(Path.DirectorySeparatorChar).Equals(Path.GetFullPath(input).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Report and input directories must differ.");
            var config = new ConfigurationBuilder().AddUserSecrets<Program>(optional: true).AddEnvironmentVariables().Build();
            var connection = config.GetConnectionString("PcBenchmark");
            if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Existing secure SQL connection is required.");
            var target = new SqlConnectionStringBuilder(connection);
            if (publish && (!target.InitialCatalog.Equals("PcBenchmark", StringComparison.OrdinalIgnoreCase) ||
                target.DataSource.ToLowerInvariant() is not ("localhost" or "." or "(local)" or "127.0.0.1")))
                throw new InvalidOperationException("Publication writes are restricted to the requested local PcBenchmark database.");
            var builder = new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlServer(connection, sql => sql.CommandTimeout(60));
            if (!publish) builder.AddInterceptors(new SelectOnlyCommandInterceptor());
            await using var db = new PcBenchmarkDbContext(builder.Options);
            var report = await new StorageCatalogPublication(db).RunAsync(input, publish, environment, cancellation.Token);
            Directory.CreateDirectory(output);
            var options = new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
            var file = Path.Combine(output, $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss-fffffff}.storage-publication.json");
            await File.WriteAllTextAsync(file, JsonSerializer.Serialize(report, options), cancellation.Token);
            Console.WriteLine(JsonSerializer.Serialize(new { report.DryRun, report.Before.Counts, BeforePublished = report.Before.Published,
                AfterPublished = report.After.Published, report.UpdatedHardware, Validated = report.Rows.Count(r => r.Status == "ValidatedDevelopmentCatalog"),
                ReviewRequired = report.Rows.Count(r => r.Status == "ReviewRequired"), report.InvariantsUnchanged, Report = file }, options));
            return 0;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException or InvalidOperationException or FileNotFoundException)
        { Console.Error.WriteLine(ex.Message); return 2; }
        catch (Exception ex) { Console.Error.WriteLine($"Storage publication failed ({ex.GetType().Name}); check secure SQL/input configuration."); return 1; }
    }
}
