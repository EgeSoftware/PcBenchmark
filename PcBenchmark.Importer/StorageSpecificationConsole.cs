using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PcBenchmark.Core.Models;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Import;
using PcBenchmark.Infrastructure.Services;

internal static class StorageSpecificationConsole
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
                else throw new ArgumentException("Only --manifest and --report accepted. Import/publish/migrate commands are unavailable in this pilot.");
            if (!values.TryGetValue("--manifest", out var manifest)) throw new ArgumentException("--manifest required.");
            var options = new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
            var inputs = JsonSerializer.Deserialize<StorageInput[]>(await File.ReadAllTextAsync(manifest, cancellation.Token), options) ?? throw new InvalidDataException("Expected input array.");
            if (inputs.Length is < 1 or > 20) throw new InvalidDataException("Expected 1..20 snapshots.");
            var output = Path.GetFullPath(values.GetValueOrDefault("--report", "outputs/storage-stage6"));
            // Reports may not be written into downloaded third-party snapshot directories.
            foreach (var input in inputs)
            {
                var directory = Path.GetFullPath(Directory.Exists(input.Path) ? input.Path : Path.GetDirectoryName(Path.GetFullPath(input.Path))!).TrimEnd(Path.DirectorySeparatorChar);
                if (output.Equals(directory, StringComparison.OrdinalIgnoreCase) || output.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Report directory must be outside source directories.");
            }
            var datasets = new List<StorageDataset>();
            foreach (var input in inputs) datasets.Add(await StorageDatasetReader.ReadAsync(input, cancellation.Token));
            var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
            var configBuilder = new ConfigurationBuilder();
            if (environment == "Development") configBuilder.AddUserSecrets<Program>(optional: true);
            var config = configBuilder.AddEnvironmentVariables().Build();
            var connection = config.GetConnectionString("PcBenchmark");
            if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Existing secure SQL connection required.");
            var cs = new SqlConnectionStringBuilder(connection) { ApplicationIntent = ApplicationIntent.ReadOnly };
            if (cs.InitialCatalog != "PcBenchmark" || cs.DataSource.ToLowerInvariant() is not ("localhost" or "." or "(local)" or "127.0.0.1"))
                throw new InvalidOperationException("Stage-6 analysis targets local PcBenchmark only.");
            await using var db = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlServer(cs.ConnectionString, s => s.CommandTimeout(120))
                .AddInterceptors(new SelectOnlyCommandInterceptor()).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking).Options);
            var report = await new StorageSpecificationEnrichment(db).AnalyzeAsync(datasets, cancellation.Token);
            Directory.CreateDirectory(output);
            var file = Path.Combine(output, "storage-dry-run.json");
            // Derived reports omit product bodies/claims. Raw snapshots remain outside the repository.
            var safe = new { report.ObservedAt, Sources = datasets.Select(d => new { d.SourceKey, d.Name, d.RepositoryUrl, d.License, d.LicenseUrl, d.Revision,
                d.DatasetSha256, d.Attribution, d.Changes, d.ObservedAt, d.ImportAllowed, d.RightsStatus, d.TotalRecords, d.ExcludedRecords,
                ProductCounts = d.Products.GroupBy(p => p.Kind).ToDictionary(g => g.Key, g => g.Count()),
                FieldCoverage = d.Products.GroupBy(p => p.Kind).ToDictionary(g => g.Key, g => g.SelectMany(p => p.Fields).GroupBy(f => f.Field).ToDictionary(f => f.Key, f => f.Count())),
                SourceVerificationDates = d.Products.Where(p => p.SourceVerifiedAt != null).Select(p => p.SourceVerifiedAt).Distinct().Order().ToArray(),
                SourceVerificationDateMissing = d.Products.Count(p => p.SourceVerifiedAt == null),
                MissingUpstreamProducts = d.Products.Count(p => p.UpstreamUrl == null),
                UpstreamUrlsAreNotVerified = true }),
                report.Before, report.After, report.DatabaseUnchanged, report.Categories, Rows = report.Rows.Select(r => new { r.Hardware.HardwareId, r.Hardware.Kind,
                    r.Hardware.Brand, r.Hardware.Model, r.Hardware.PartNumbers, r.SourceKey, r.Status, r.Reason, r.CandidateIds,
                    PotentialFields = r.PotentialFields.Select(f => f.Field), r.Errors }),
                report.UniqueExactHardware, report.PotentialUniqueFields, report.SafelyImportableHardware, report.SavedRows };
            await File.WriteAllTextAsync(file, JsonSerializer.Serialize(safe, options), cancellation.Token);
            await File.WriteAllTextAsync(Path.Combine(output, "Storage-Stage6-TR.md"), Markdown(report), cancellation.Token);
            Console.WriteLine(JsonSerializer.Serialize(new { report.DatabaseUnchanged, report.UniqueExactHardware, report.PotentialUniqueFields,
                report.SafelyImportableHardware, report.SavedRows, report.Categories, Report = file }, options));
            return report.DatabaseUnchanged ? 0 : 1;
        }
        catch (OperationCanceledException) { Console.Error.WriteLine("Analysis cancelled; only SELECT available."); return 130; }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException or JsonException or InvalidOperationException)
        { Console.Error.WriteLine(ex.Message); return 2; }
        catch (Exception ex) { Console.Error.WriteLine($"Storage analysis failed ({ex.GetType().Name}); check local files and secure SQL access. No SQL writes available."); return 1; }
    }
    private static string Markdown(StorageDryRunReport report)
    {
        var text = new StringBuilder("# 6. Aşama: RAM ve Depolama Salt Okunur Kaynak Analizi\n\n");
        text.AppendLine($"SQL Hardware: {report.Before.HardwareCount}; benchmark: {report.Before.BenchmarkCount}. Veritabanı değişmedi: {report.DatabaseUnchanged}.\n");
        text.AppendLine("| Kaynak | Kategori | SQL | Kaynak ürün | ExactMatch | ReviewRequired | NotFound | Potansiyel alan |\n|---|---|---:|---:|---:|---:|---:|---:|");
        foreach (var c in report.Categories) text.AppendLine($"| {c.SourceKey} | {c.Kind} | {c.HardwareCount} | {c.SourceProducts} | {c.ExactMatch} | {c.ReviewRequired} | {c.NotFound} | {c.PotentialFieldCount} |");
        text.AppendLine($"\nKaynaklar arası tekilleştirilmiş kesin kimlik: **{report.UniqueExactHardware}** donanım, **{report.PotentialUniqueFields}** alan. Bunlar doğrulanmış teknik değer veya kullanım izni değildir. Güvenli gerçek aktarım: **0**.\n");
        foreach (var s in report.Sources) text.AppendLine($"- [{s.Name}]({s.RepositoryUrl}): {s.License}; {s.RightsStatus}; ImportAllowed=false. Revision: `{s.Revision}`; SHA256: `{s.DatasetSha256}`. Atıf: {s.Attribution}. Değişiklikler: {s.Changes}");
        foreach (var kind in new[] { HardwareKind.Ram, HardwareKind.Ssd, HardwareKind.Hdd, HardwareKind.Usb })
        {
            text.AppendLine($"\n## {kind}: 10 farklı gerçek SQL ürünü\n\nKaynakta kesin eşleşme yoksa aşağıdaki satırlar inceleme/bulunamadı örnekleridir; eşleşme olarak sayılmaz.\n\n| HardwareId | Marka / model | Sonuç | Kaynak ürün kimliği | Eksik/engel |\n|---:|---|---|---|---|");
            foreach (var row in report.Rows.Where(r => r.Hardware.Kind == kind).OrderBy(r => r.Status).GroupBy(r => r.Hardware.HardwareId).Select(g => g.First()).Take(10))
                text.AppendLine($"| {row.Hardware.HardwareId} | {Escape(row.Hardware.Brand + " " + row.Hardware.Model)} | {row.Status} ({row.SourceKey}) | {string.Join(", ", row.CandidateIds.Take(3))} | {Escape(string.Join("; ", row.Errors))} |");
        }
        text.AppendLine("\nAlan kapsamı, eksik alanlar, tüm 2.716 ürünün kaynak bazlı kararları ve değişmezlik hash'leri JSON dosyasında. Ham veri, fiyat ve üçüncü taraf ürün açıklamaları rapora gömülmedi. Lisans/üretici araştırması ve migration planı için docs/StorageSpecifications-Stage6.md dosyasına bakın.");
        return text.ToString();
    }
    private static string Escape(string value) => value.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
}
