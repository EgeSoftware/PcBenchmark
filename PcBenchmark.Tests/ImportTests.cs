using System.Runtime.CompilerServices;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Services;

namespace PcBenchmark.Tests;

public sealed class ImportTests
{
    [Fact]
    public async Task ImportsAndUpdatesWithoutDuplicatingMeasurements()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        await using var db = await CreateDatabase(connection);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new BenchmarkImportService(db, cache);
        var row = Row();
        Assert.Equal(new ImportReport(1, 0), await service.ImportAsync(new Reader(row), Stream.Null, CancellationToken.None));
        Assert.Equal(new ImportReport(0, 1), await service.ImportAsync(new Reader(row with { Value = 150 }), Stream.Null, CancellationToken.None));
        Assert.Equal(150m, (await db.BenchmarkResults.SingleAsync()).Value);
    }
    [Theory]
    [InlineData("negative")]
    [InlineData("sample")]
    [InlineData("unknown")]
    [InlineData("kind")]
    [InlineData("duplicate")]
    [InlineData("future")]
    public async Task RejectsInvalidBatchWithoutSavingPartialResults(string invalid)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        await using var db = await CreateDatabase(connection);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var good = Row();
        var bad = good with { Scenario = "invalid-fixture" };
        bad = invalid switch { "negative" => bad with { Value = -1 }, "sample" => bad with { SampleCount = 0 },
            "unknown" => bad with { HardwareSlug = "missing" }, "kind" => bad with { MetricKey = "gpu-fixture" },
            "duplicate" => good, "future" => bad with { MeasuredAt = DateTimeOffset.UtcNow.AddDays(10) }, _ => bad };
        await Assert.ThrowsAsync<InvalidDataException>(() => new BenchmarkImportService(db, cache).ImportAsync(new Reader(good, bad), Stream.Null, CancellationToken.None));
        Assert.Empty(await db.BenchmarkResults.ToListAsync());
    }
    private static BenchmarkImportRow Row() => new("test-fixture-1", "cpu-fixture", "test-only", "v1", 100, 10, DateTimeOffset.UnixEpoch.AddDays(100));
    private static async Task<PcBenchmarkDbContext> CreateDatabase(SqliteConnection connection)
    {
        var db = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var h = BenchmarkComparerTests.Product(1); h.Brand = new() { Name = "Test brand" }; h.Manufacturer = new() { Name = "Test manufacturer" };
        db.Hardware.Add(h);
        db.BenchmarkSources.Add(new() { Name = "fixture", ReferenceUrl = "https://example.invalid/test-only" });
        foreach (var kind in new[] { HardwareKind.Cpu, HardwareKind.Gpu })
            db.BenchmarkMetrics.Add(new() { Key = kind.ToString().ToLowerInvariant() + "-fixture", Name = "Test metric", MeasurementType = "test", Unit = "points", HardwareKind = kind, HigherIsBetter = true });
        await db.SaveChangesAsync(); return db;
    }
    private sealed class Reader(params BenchmarkImportRow[] rows) : IBenchmarkImportReader
    {
        public string SourceName => "fixture";
        public async IAsyncEnumerable<BenchmarkImportRow> ReadAsync(Stream input, [EnumeratorCancellation] CancellationToken cancellationToken)
        { foreach (var row in rows) { cancellationToken.ThrowIfCancellationRequested(); yield return row; await Task.Yield(); } }
    }
}
