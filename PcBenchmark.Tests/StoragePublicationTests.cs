using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Import;
using PcBenchmark.Infrastructure.Services;

namespace PcBenchmark.Tests;

public sealed class StoragePublicationTests
{
    [Fact]
    public async Task OnlyVerifiedIdentitiesArePublishedAndBenchmarkSpecificationsRemainUntouched()
    {
        var directory = Path.Combine(Path.GetTempPath(), "PcBenchmark-storage-fixture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
            await using var db = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlite(connection).Options);
            await db.Database.EnsureCreatedAsync();
            var source = new BenchmarkSource { Name = HardwareCsvImportService.SourceName, ReferenceUrl = HardwareCsvImportService.SourceUrl };
            foreach (var kind in StorageCatalogPublication.Kinds)
            {
                var csv = "Type,Part Number,Brand,Model,Rank,Benchmark,Samples,URL\n" +
                    $"{kind},,ALPHA,Fixture {kind} A,1,100.5,10,https://{kind.ToString().ToLowerInvariant()}.userbenchmark.com/SpeedTest/100/fixture-a\n" +
                    $"{kind},,ALPHA,Fixture {kind} B,2,99.5,9,https://{kind.ToString().ToLowerInvariant()}.userbenchmark.com/SpeedTest/101/fixture-b\n";
                await File.WriteAllTextAsync(Path.Combine(directory, $"{kind.ToString().ToUpperInvariant()}_UserBenchmarks.csv"), csv);
                using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
                var reader = await UserBenchmarkCsvReader.CreateAsync(stream, default);
                await foreach (var parsed in reader.ReadAsync(stream, kind, default))
                {
                    var row = parsed.Value!;
                    var h = new Hardware { Kind = kind, Brand = new() { Name = row.Brand }, Model = row.Model, Slug = HardwareNormalization.Slug(row), IsPublished = false };
                    // Use one brand object per category to satisfy the unique brand-name constraint.
                    var existing = db.ChangeTracker.Entries<Brand>().Select(e => e.Entity).FirstOrDefault(b => b.Name == row.Brand);
                    if (existing != null) h.Brand = existing;
                    var reference = new HardwareExternalReference { Hardware = h, Source = source, IdentityKey = row.IdentityKey,
                        ProviderProductId = row.ProviderProductId, NormalizedBrand = row.Brand, NormalizedModel = row.Model,
                        SourceUrl = row.Model.EndsWith("B", StringComparison.Ordinal) ? "https://other.invalid/wrong" : row.Url, LastFingerprint = row.Fingerprint };
                    h.Benchmarks.Add(new() { Source = source, ExternalReference = reference, Metric = new() { Key = $"fixture-{kind}-{row.Rank}", Name = "Synthetic",
                        HardwareKind = kind, MeasurementType = "fixture" }, Value = row.Benchmark, Rank = row.Rank, SampleCount = row.Samples,
                        IsComparable = false, Scenario = "fixture", MethodologyVersion = "fixture" });
                    db.Hardware.Add(h);
                }
            }
            db.Hardware.Add(new() { Kind = HardwareKind.Cpu, Brand = new() { Name = "CPU fixture" }, Model = "Synthetic CPU", Slug = "synthetic-cpu", IsPublished = true });
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            var service = new StorageCatalogPublication(db);
            var dry = await service.RunAsync(directory, publish: false, "Development");
            Assert.Equal(4, dry.Rows.Count(r => r.Status == "ReviewRequired")); Assert.Equal(0, dry.UpdatedHardware);
            var published = await service.RunAsync(directory, publish: true, "Development");
            Assert.Equal(4, published.UpdatedHardware); Assert.True(published.InvariantsUnchanged);
            Assert.Equal(dry.Before.BenchmarkSha256, published.After.BenchmarkSha256);
            Assert.Equal(dry.Before.HardwareInvariantSha256, published.After.HardwareInvariantSha256);
            Assert.Equal(dry.Before.ProvenanceSha256, published.After.ProvenanceSha256);
            Assert.Equal(5, await db.Hardware.CountAsync(h => h.IsPublished)); Assert.Equal(4, await db.Hardware.CountAsync(h => !h.IsPublished));
            Assert.Equal(0, (await service.RunAsync(directory, publish: true, "Development")).UpdatedHardware);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.RunAsync(directory, publish: true, "Production"));
        }
        finally { Directory.Delete(directory, recursive: true); }
    }
}
