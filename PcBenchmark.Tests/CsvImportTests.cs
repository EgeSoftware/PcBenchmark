using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Import;
using PcBenchmark.Infrastructure.Services;

namespace PcBenchmark.Tests;

public sealed class CsvImportTests
{
    private const string Header = "Type,Part Number,Brand,Model,Rank,Benchmark,Samples,URL\n";
    private const string CpuRow = "CPU,PN1,Intel,Fixture CPU,1,123.4,10,https://cpu.userbenchmark.com/SpeedTest/123/Fixture\n";

    [Fact]
    public async Task ReadsRealShapeWithBomQuotedEscapesAndMultilineFields()
    {
        var csv = Header + "CPU,PN1,Intel,\"Fixture, \"\"CPU\"\"\nEdition\",1,123.4,10,https://cpu.userbenchmark.com/SpeedTest/123/Fixture\n";
        using var stream = new MemoryStream(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray());
        var reader = await UserBenchmarkCsvReader.CreateAsync(stream, default);
        Assert.True(reader.HasBom);
        var rows = await Read(reader, stream, HardwareKind.Cpu);
        var row = Assert.Single(rows);
        Assert.Equal(2, row.Line);
        Assert.Null(row.Error);
        Assert.Equal("Fixture, \"CPU\" Edition", row.Value!.Model);
        Assert.Equal(123.4m, row.Value.Benchmark);
        Assert.Equal("Cpu:speedtest:123", row.Value.ProviderProductId);
    }

    [Fact]
    public async Task PreservesLiteralInchMarksUsedByActualUserBenchmarkExports()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Header + CpuRow.Replace("Fixture CPU", "Fixture 2.5\" edition")));
        var reader = await UserBenchmarkCsvReader.CreateAsync(stream, default);
        var row = Assert.Single(await Read(reader, stream, HardwareKind.Cpu));
        Assert.Null(row.Error); Assert.Equal("Fixture 2.5\" edition", row.Value!.Model);
    }

    [Fact]
    public async Task HandlesExplicitCommaDecimalCultureAndMissingOptionalNumbers()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Header.Replace(',', ';')
            + "CPU;;Intel;Fixture CPU;;123,4;;https://cpu.userbenchmark.com/SpeedTest/123/Fixture\n"));
        var reader = await UserBenchmarkCsvReader.CreateAsync(stream, default);
        var row = Assert.Single(await Read(reader, stream, HardwareKind.Cpu)).Value!;
        Assert.Equal(123.4m, row.Benchmark);
        Assert.Null(row.PartNumber); Assert.Null(row.Samples); Assert.Null(row.Rank);
    }

    [Theory]
    [InlineData("Brand", "")]
    [InlineData("Model", "")]
    [InlineData("Benchmark", "oops")]
    [InlineData("Benchmark", "-1")]
    [InlineData("Benchmark", "123.12345")]
    [InlineData("Samples", "0")]
    [InlineData("Rank", "-3")]
    [InlineData("Type", "")]
    [InlineData("Type", "Alien")]
    [InlineData("Type", "GPU")]
    [InlineData("Type", "0")]
    [InlineData("URL", "https://example.invalid/SpeedTest/123")]
    public async Task InvalidRowsHaveFileAndPhysicalLineWithoutDatabaseWrites(string field, string value)
    {
        await using var fixture = await Fixture.Create();
        var fields = CpuRow.TrimEnd('\n').Split(',');
        fields[Array.IndexOf(UserBenchmarkCsvReader.ExpectedHeaders, field)] = value;
        await fixture.Set(HardwareKind.Cpu, string.Join(',', fields) + "\n");
        var report = await fixture.Run(dryRun: false);
        Assert.Equal(1, report.InvalidRows);
        var error = Assert.Single(fixture.Sink.Rows);
        Assert.Equal("CPU_UserBenchmarks.csv", error.FileName); Assert.Equal(2, error.Line);
        Assert.Equal("Invalid", error.Status);
        Assert.Empty(await fixture.Db.Hardware.ToListAsync());
        Assert.Empty(await fixture.Db.BenchmarkSources.ToListAsync());
    }

    [Fact]
    public async Task RejectsMissingHeadersAndInvalidUtf8InsteadOfGuessing()
    {
        using var missing = new MemoryStream(Encoding.UTF8.GetBytes("Type,Brand\nCPU,Intel\n"));
        await Assert.ThrowsAsync<InvalidDataException>(() => UserBenchmarkCsvReader.CreateAsync(missing, default));
        using var invalid = new MemoryStream(Encoding.UTF8.GetBytes(Header).Concat(new byte[] { 0xff }).ToArray());
        await Assert.ThrowsAsync<DecoderFallbackException>(() => UserBenchmarkCsvReader.CreateAsync(invalid, default));
    }

    [Fact]
    public async Task ExactDuplicateAndRepeatedImportCreateNoDuplicateHardwareResultsOrBatches()
    {
        await using var fixture = await Fixture.Create();
        await fixture.Set(HardwareKind.Cpu, CpuRow + CpuRow);
        var first = await fixture.Run(false);
        Assert.Equal(1, first.NewHardware); Assert.Equal(1, first.DuplicateRows);
        var second = await fixture.Run(false);
        Assert.Equal(0, second.NewHardware); Assert.Equal(0, second.UpdatedHardware);
        Assert.Equal(1, second.UnchangedRows); Assert.Equal(1, second.DuplicateRows);
        Assert.Single(await fixture.Db.Hardware.ToListAsync());
        Assert.Single(await fixture.Db.BenchmarkResults.ToListAsync());
        Assert.Single(await fixture.Db.BenchmarkImportBatches.ToListAsync());
        var product = await fixture.Db.Hardware.SingleAsync();
        Assert.False(product.IsPublished); Assert.Null(product.ManufacturerId);
        Assert.Null(product.Cpu);
    }

    [Fact]
    public async Task SameModelDifferentPartNumbersRequireReviewThenKeepRelatedParts()
    {
        await using var fixture = await Fixture.Create();
        await fixture.Set(HardwareKind.Cpu, CpuRow + CpuRow.Replace("PN1", "PN2"));
        var dry = await fixture.Run(true);
        Assert.Equal(2, dry.ReviewRows); Assert.Equal(0, dry.NewHardware);
        var identity = fixture.Sink.Rows[0].IdentityKey!;
        var approved = await fixture.Run(false, reviewed: new HashSet<string> { identity }, batchSize: 1);
        Assert.Equal(1, approved.NewHardware);
        Assert.Equal(2, await fixture.Db.HardwarePartNumbers.CountAsync());
        Assert.Single(await fixture.Db.Hardware.ToListAsync());
        Assert.All(fixture.Sink.Rows, r => Assert.NotNull(r.HardwareId));
        var repeated = await fixture.Run(false);
        Assert.Equal(0, repeated.UpdatedHardware); Assert.Equal(0, repeated.ReviewRows); Assert.Equal(1, repeated.UnchangedRows);
    }

    [Fact]
    public async Task SharedUrlDifferentGpuModelsStaySeparateAndMissingVramIsNotInvented()
    {
        await using var fixture = await Fixture.Create();
        await fixture.Set(HardwareKind.Gpu, "GPU,A,Asus,Fixture 16GB OC,1,183,10,https://gpu.userbenchmark.com/Fixture/Rating/42\n"
            + "GPU,B,MSI,Fixture 8GB Ventus,1,183,10,https://gpu.userbenchmark.com/Fixture/Rating/42\n");
        Assert.Equal(2, (await fixture.Run(false)).NewHardware);
        Assert.Equal(2, await fixture.Db.HardwareExternalReferences.CountAsync());
        Assert.Equal(1, await fixture.Db.HardwareExternalReferences.Select(r => r.ProviderProductId).Distinct().CountAsync());
        Assert.All(await fixture.Db.Hardware.Include(h => h.Gpu).ToListAsync(), h => Assert.Null(h.Gpu));
    }

    [Fact]
    public async Task InvisibleUnicodeFormatMarkCannotHideConflictingPartNumbers()
    {
        await using var fixture = await Fixture.Create();
        await fixture.Set(HardwareKind.Gpu,
            "GPU,\u200e08G-P5-3767-KL,EVGA,Fixture 3070 Ti,1,123,10,https://gpu.userbenchmark.com/Fixture/Rating/4116\n"
            + "GPU,08G-P5-3767-KL,EVGA,Fixture 3070,2,120,10,https://gpu.userbenchmark.com/Fixture/Rating/4083\n");
        Assert.Equal("08G-P5-3767-KL", HardwareNormalization.PartKey("\u200e08G-P5-3767-KL"));
        var report = await fixture.Run(false);
        Assert.Equal(2, report.ReviewRows); Assert.Equal(0, report.NewHardware);
        Assert.Empty(await fixture.Db.Hardware.ToListAsync());
        Assert.Empty(await fixture.Db.HardwarePartNumbers.ToListAsync());
    }

    [Fact]
    public async Task SamePartNumberConflictingModelsAreQuarantinedEvenWithApproval()
    {
        await using var fixture = await Fixture.Create();
        await fixture.Set(HardwareKind.Cpu, CpuRow + CpuRow.Replace("Fixture CPU", "Fixture CPU 2").Replace("/123/", "/124/"));
        var report = await fixture.Run(false);
        Assert.Equal(2, report.ReviewRows); Assert.Equal(0, report.NewHardware);
        Assert.Empty(await fixture.Db.Hardware.ToListAsync());
    }

    [Fact]
    public async Task SlugCollisionGetsStableSuffixAndSecondRunStaysIdempotent()
    {
        await using var fixture = await Fixture.Create();
        await fixture.Set(HardwareKind.Cpu, CpuRow.Replace("Fixture CPU", "Fixture CPU +")
            + CpuRow.Replace("PN1", "PN2").Replace("Fixture CPU", "Fixture CPU -").Replace("/123/", "/124/"));
        var first = await fixture.Run(false);
        Assert.Equal(1, first.SlugCollisions); Assert.Equal(2, first.NewHardware);
        Assert.Equal(2, await fixture.Db.Hardware.Select(h => h.Slug).Distinct().CountAsync());
        var second = await fixture.Run(false); Assert.Equal(0, second.NewHardware); Assert.Equal(0, second.UpdatedHardware);
    }

    [Fact]
    public async Task RegistersSeparateSourceUnknownDatesUnitsAndImmutableUpdateHistory()
    {
        await using var fixture = await Fixture.Create();
        fixture.Db.BenchmarkSources.Add(new() { Name = "Geekbench", ReferenceUrl = "https://example.invalid" });
        await fixture.Db.SaveChangesAsync();
        await fixture.Set(HardwareKind.Cpu, CpuRow);
        await fixture.Run(false);
        await fixture.Set(HardwareKind.Cpu, CpuRow.Replace("123.4", "150.5").Replace(",1,", ",2,"));
        Assert.Equal(1, (await fixture.Run(false)).UpdatedHardware);
        var results = await fixture.Db.BenchmarkResults.Include(r => r.Source).Include(r => r.Metric).OrderBy(r => r.Id).ToListAsync();
        Assert.Equal(2, results.Count); Assert.Equal(123.4m, results[0].Value); Assert.Equal(150.5m, results[1].Value);
        Assert.All(results, r => { Assert.Equal("UserBenchmark", r.Source.Name); Assert.Null(r.MeasuredAt);
            Assert.NotNull(r.ObservedAt); Assert.Null(r.Metric.Unit); Assert.False(r.IsComparable); Assert.NotNull(r.ImportBatchId); });
        Assert.Equal(2, results[1].Rank);
        Assert.Empty(BenchmarkComparer.Compare(BenchmarkComparerTests.Product(1, results[0]), BenchmarkComparerTests.Product(2, results[1])));
    }

    [Fact]
    public async Task DryRunLeavesEveryTableAndTrackerUnchanged()
    {
        await using var fixture = await Fixture.Create();
        await fixture.Set(HardwareKind.Cpu, CpuRow);
        var before = await fixture.Db.Database.SqlQueryRaw<int>("SELECT total_changes() AS Value").SingleAsync();
        var report = await fixture.Run(true);
        Assert.Equal(1, report.NewHardware);
        Assert.Equal(before, await fixture.Db.Database.SqlQueryRaw<int>("SELECT total_changes() AS Value").SingleAsync());
        Assert.Empty(fixture.Db.ChangeTracker.Entries());
        Assert.Empty(await fixture.Db.BenchmarkSources.ToListAsync());
        Assert.Empty(await fixture.Db.BenchmarkImportBatches.ToListAsync());
    }

    [Fact]
    public async Task FailedBatchRollsBackHardwarePartsSourceMetricAndResultsAfterSqlWasExecuted()
    {
        var failure = new FailAfterSave();
        await using var fixture = await Fixture.Create(failure);
        await fixture.Set(HardwareKind.Cpu, CpuRow);
        failure.Enabled = true;
        var report = await fixture.Run(false);
        Assert.Equal(1, report.FailedBatches); Assert.Equal(0, report.NewHardware);
        Assert.True(failure.SawPersistedRows);
        Assert.Empty(await fixture.Db.Hardware.ToListAsync());
        Assert.Empty(await fixture.Db.Brands.ToListAsync()); Assert.Empty(await fixture.Db.BenchmarkSources.ToListAsync());
        Assert.Empty(await fixture.Db.BenchmarkMetrics.ToListAsync()); Assert.Empty(await fixture.Db.BenchmarkResults.ToListAsync());
        Assert.Empty(await fixture.Db.HardwarePartNumbers.ToListAsync()); Assert.Empty(await fixture.Db.HardwareExternalReferences.ToListAsync());
        Assert.Empty(await fixture.Db.BenchmarkImportBatches.ToListAsync());
        Assert.Empty(fixture.Db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task FailedLaterBatchPreservesEarlierCommitAndRetryOnlyImportsTheMissingProduct()
    {
        var failure = new FailAfterSave { FailOnSaveNumber = 2 };
        await using var fixture = await Fixture.Create(failure);
        await fixture.Set(HardwareKind.Cpu, CpuRow + CpuRow.Replace("PN1", "PN2").Replace("Fixture CPU", "Other CPU").Replace("/123/", "/124/"));
        failure.Enabled = true;
        var report = await fixture.Run(false, batchSize: 1);
        Assert.Equal(1, report.CommittedBatches); Assert.Equal(1, report.FailedBatches); Assert.Equal(1, report.NewHardware);
        Assert.Single(await fixture.Db.Hardware.ToListAsync());
        Assert.Single(await fixture.Db.BenchmarkResults.ToListAsync());
        failure.Enabled = false; fixture.Db.ChangeTracker.Clear();
        var retry = await fixture.Run(false, batchSize: 1);
        Assert.Equal(1, retry.NewHardware); Assert.Equal(1, retry.UnchangedRows); Assert.Equal(0, retry.FailedBatches);
        Assert.Equal(2, await fixture.Db.Hardware.CountAsync()); Assert.Equal(2, await fixture.Db.BenchmarkResults.CountAsync());
    }

    [Fact]
    public async Task MissingSixthFilePreflightPreventsAnyEarlierFileFromBeingImported()
    {
        await using var fixture = await Fixture.Create();
        await fixture.Set(HardwareKind.Cpu, CpuRow);
        File.Delete(Path.Combine(fixture.Directory, "USB_UserBenchmarks.csv"));
        await Assert.ThrowsAsync<FileNotFoundException>(() => fixture.Run(false));
        Assert.Empty(await fixture.Db.Hardware.ToListAsync());
    }

    [Fact]
    public async Task UnmappedExistingSameModelRequiresReviewWithoutChangingTheProduct()
    {
        await using var fixture = await Fixture.Create();
        fixture.Db.Hardware.Add(new() { Kind = HardwareKind.Cpu, Brand = new() { Name = "Intel" },
            Model = "Fixture CPU", Slug = "editorial-existing", IsPublished = true });
        await fixture.Db.SaveChangesAsync(); fixture.Db.ChangeTracker.Clear();
        await fixture.Set(HardwareKind.Cpu, CpuRow);
        Assert.Equal(1, (await fixture.Run(false)).ReviewRows);
        Assert.Single(await fixture.Db.Hardware.ToListAsync());
        Assert.Empty(await fixture.Db.HardwareExternalReferences.ToListAsync());
    }

    [Fact]
    public async Task PublishedCpuGpuRamSsdHddAndUsbUseExistingCatalogAndPartSearch()
    {
        await using var fixture = await Fixture.Create();
        foreach (var kind in HardwareCsvImportService.SupportedKinds)
            await fixture.Set(kind, CpuRow.Replace("CPU", kind.ToString().ToUpperInvariant()).Replace("cpu.userbenchmark", $"{kind.ToString().ToLowerInvariant()}.userbenchmark"));
        Assert.Equal(6, (await fixture.Run(false, publish: true)).NewHardware);
        var catalog = new HardwareCatalog(fixture.Db, fixture.Cache, NullLogger<HardwareCatalog>.Instance, new(true));
        foreach (var kind in HardwareCsvImportService.SupportedKinds)
        {
            var item = Assert.Single((await catalog.SearchAsync(kind, "pn1", default)).Items);
            var hardware = await catalog.FindAsync(kind, item.Slug, default);
            Assert.NotNull(hardware); Assert.Single(hardware.Benchmarks); Assert.Null(hardware.Manufacturer);
        }
        // History remains in SQL, while detail shows only the latest source observation.
        await fixture.Set(HardwareKind.Cpu, CpuRow.Replace("123.4", "151"));
        await fixture.Run(false, publish: true);
        var cpu = Assert.Single((await catalog.SearchAsync(HardwareKind.Cpu, null, default)).Items);
        Assert.Equal(151m, Assert.Single((await catalog.FindAsync(HardwareKind.Cpu, cpu.Slug, default))!.Benchmarks).Value);
    }

    [Fact]
    public async Task RequiresExplicitImportConfirmationAndSupportsCancellation()
    {
        await using var fixture = await Fixture.Create();
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Service.RunAsync(new(fixture.Directory, DryRun: false), fixture.Sink, default));
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.Service.RunAsync(new(fixture.Directory), fixture.Sink, cancelled.Token));
    }

    private static async Task<List<CsvReadRow>> Read(UserBenchmarkCsvReader reader, Stream stream, HardwareKind kind)
    { var rows = new List<CsvReadRow>(); await foreach (var row in reader.ReadAsync(stream, kind, default)) rows.Add(row); return rows; }

    private sealed class CollectingSink : ICsvImportReportSink
    {
        public List<CsvRowReport> Rows { get; } = [];
        public ValueTask WriteAsync(CsvRowReport row, CancellationToken ct) { Rows.Add(row); return ValueTask.CompletedTask; }
    }
    private sealed class FailAfterSave : SaveChangesInterceptor
    {
        public bool Enabled { get; set; }
        public bool SawPersistedRows { get; private set; }
        public int FailOnSaveNumber { get; init; } = 1;
        private int saveNumber;
        public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken ct = default)
        {
            if (Enabled && ++saveNumber == FailOnSaveNumber && eventData.Context is PcBenchmarkDbContext db)
            {
                SawPersistedRows = await db.Hardware.AnyAsync(ct);
                throw new InvalidOperationException("Test failure after SQL, before commit.");
            }
            return result;
        }
    }
    private sealed class Fixture : IAsyncDisposable
    {
        public string Directory { get; } = Path.Combine(Path.GetTempPath(), "PcBenchmark-csv-tests-" + Guid.NewGuid().ToString("N"));
        public required SqliteConnection Connection { get; init; }
        public required PcBenchmarkDbContext Db { get; init; }
        public MemoryCache Cache { get; } = new(new MemoryCacheOptions());
        public CollectingSink Sink { get; } = new();
        public HardwareCsvImportService Service => new(Db, Cache, NullLogger<HardwareCsvImportService>.Instance);
        public static async Task<Fixture> Create(params IInterceptor[] interceptors)
        {
            var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
            var db = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlite(connection).AddInterceptors(interceptors).Options);
            await db.Database.EnsureCreatedAsync();
            var fixture = new Fixture { Connection = connection, Db = db };
            System.IO.Directory.CreateDirectory(fixture.Directory);
            foreach (var kind in HardwareCsvImportService.SupportedKinds) await fixture.Set(kind, "");
            return fixture;
        }
        public Task Set(HardwareKind kind, string data) => File.WriteAllTextAsync(Path.Combine(Directory,
            $"{kind.ToString().ToUpperInvariant()}_UserBenchmarks.csv"), Header + data, new UTF8Encoding(false));
        public Task<CsvImportReport> Run(bool dryRun, IReadOnlySet<string>? reviewed = null, int batchSize = 200, bool publish = false)
        { Sink.Rows.Clear(); return Service.RunAsync(new(Directory, dryRun, batchSize, true, publish, reviewed), Sink, default); }
        public async ValueTask DisposeAsync()
        { await Db.DisposeAsync(); await Connection.DisposeAsync(); Cache.Dispose(); System.IO.Directory.Delete(Directory, recursive: true); }
    }
}
