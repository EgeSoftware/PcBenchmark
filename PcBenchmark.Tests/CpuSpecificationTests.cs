using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Services;

namespace PcBenchmark.Tests;

public sealed class CpuSpecificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
    private const string IntelUrl = "https://www.intel.com/content/www/us/en/products/sku/999/test-processor/specifications.html";
    private static CpuProductEvidence Product(string model = "Fixture CPU 123K") => new(1, "Intel", model,
        "Fixture manufacturer's CPU", "999", CpuSegment.Desktop, IntelUrl, Now.AddDays(-1), true, true,
        "Synthetic unit-test evidence, never imported to application SQL Server.", [], CpuSourceAccess.Restricted,
        "https://www.intel.com/content/www/us/en/legal/terms-of-use.html", []);
    private static CpuIdentity Identity(string model = "Fixture CPU 123K") => new(1, "Intel", model, []);
    private static CpuFieldEvidence Field(CpuField field = CpuField.Cores, string value = "8", string? unit = "count") =>
        new(field, value, unit, "Synthetic field", IntelUrl, Now.AddDays(-1), true);

    [Fact]
    public void ExactMatchPreservesFullIdentityAndRestrictedAccessDoesNotImplyPermission()
    {
        var evidence = Product("Fixture™ CPU 123K");
        Assert.Equal(CpuMatchStatus.ExactMatch, CpuSpecificationMatcher.Match(Identity("  fixture CPU   123k  "), evidence, Now).Status);
        Assert.Equal(CpuSourceAccess.Restricted, evidence.Access);
    }

    [Theory]
    [InlineData("K", "KF")]
    [InlineData("K", "F")]
    [InlineData("", "F")]
    [InlineData("X", "X3D")]
    [InlineData("", "G")]
    [InlineData("U", "H")]
    [InlineData("H", "HX")]
    [InlineData("K", "KS")]
    [InlineData("", "PRO")]
    [InlineData(" v3", " v4")]
    public void DifferentSuffixesAndRevisionsRequireReview(string left, string right) =>
        Assert.Equal(CpuMatchStatus.ReviewRequired, CpuSpecificationMatcher.Match(Identity("Fixture CPU 123" + left), Product("Fixture CPU 123" + right), Now).Status);

    [Fact]
    public void BrandSegmentAndFullVariantAreNotGuessed()
    {
        Assert.Equal(CpuMatchStatus.ReviewRequired, CpuSpecificationMatcher.Match(Identity() with { Brand = "AMD" }, Product(), Now).Status);
        Assert.Equal(CpuMatchStatus.ReviewRequired, CpuSpecificationMatcher.Match(Identity() with { Segment = CpuSegment.Mobile }, Product(), Now).Status);
        Assert.Equal(CpuMatchStatus.ReviewRequired, CpuSpecificationMatcher.Match(Identity("Fixture CPU 123K Engineering Sample"), Product(), Now).Status);
    }

    [Fact]
    public void PartNumbersRequireIntersectionAndDoNotErasePackagingSuffixes()
    {
        var identity = Identity() with { PartNumbers = ["BOX-WOF"] };
        Assert.Equal(CpuMatchStatus.ExactMatch, CpuSpecificationMatcher.Match(identity, Product() with { PartNumbers = ["TRAY", "box-wof"] }, Now).Status);
        Assert.Equal(CpuMatchStatus.ReviewRequired, CpuSpecificationMatcher.Match(identity, Product() with { PartNumbers = ["BOX-POF"] }, Now).Status);
    }

    [Theory]
    [InlineData("http://www.intel.com/content/www/us/en/products/sku/999/a/specifications.html")]
    [InlineData("https://www.intel.com.evil.test/content/www/us/en/products/sku/999/a/specifications.html")]
    [InlineData("https://www.intel.com@evil.test/content/www/us/en/products/sku/999/a/specifications.html")]
    [InlineData("https://user@www.intel.com/content/www/us/en/products/sku/999/a/specifications.html")]
    [InlineData("https://www.intel.com:8443/content/www/us/en/products/sku/999/a/specifications.html")]
    [InlineData("https://www.intel.com/content/www/us/en/ark.html")]
    [InlineData("https://www.intel.com/content/www/us/en/ark/products/series/999/test/specifications.html")]
    [InlineData("https://www.amd.com/en/products/processors/desktops/ryzen/7000-series/test.html")]
    public void SourceValidationRejectsUntrustedHostsLandingPagesAndWrongManufacturer(string url) =>
        Assert.Equal(CpuMatchStatus.ReviewRequired, CpuSpecificationMatcher.Match(Identity(), Product() with { SourceUrl = url }, Now).Status);

    [Fact]
    public void AccessibleDomainAloneDoesNotVerifyProductIdentity()
    {
        Assert.Equal(CpuMatchStatus.ReviewRequired, CpuSpecificationMatcher.Match(Identity(), Product() with { IdentityVerified = false }, Now).Status);
        Assert.Equal(CpuMatchStatus.ReviewRequired, CpuSpecificationMatcher.Match(Identity(), Product() with { PageReadConfirmed = false }, Now).Status);
        Assert.Equal(CpuMatchStatus.ReviewRequired, CpuSpecificationMatcher.Match(Identity(), Product() with { ObservedAt = Now.AddDays(1) }, Now).Status);
        Assert.Equal(CpuMatchStatus.ReviewRequired, CpuSpecificationMatcher.Match(Identity(), Product() with { ProductId = "998" }, Now).Status);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-8")]
    [InlineData("unknown")]
    [InlineData("8.5")]
    [InlineData("2147483648")]
    public void InvalidOrMissingNumericFieldsAreRejected(string value) =>
        Assert.NotNull(CpuSpecificationMatcher.ValidateField(Product(), Field(value: value), Now));

    [Fact]
    public void UnitsDatesAndFieldVerificationAreExplicit()
    {
        Assert.NotNull(CpuSpecificationMatcher.ValidateField(Product(), Field(CpuField.BaseClockGhz, "3500", "MHz"), Now));
        Assert.NotNull(CpuSpecificationMatcher.ValidateField(Product(), Field() with { Verified = false }, Now));
        Assert.NotNull(CpuSpecificationMatcher.ValidateField(Product(), Field() with { SourceUrl = "https://example.org" }, Now));
        Assert.NotNull(CpuSpecificationMatcher.ValidateField(Product(), Field(CpuField.BaseClockGhz, "3.1234", "GHz"), Now));
        var quarter = Field(CpuField.ReleaseDate, "2024-Q1", null) with { DatePrecision = CpuDatePrecision.Quarter };
        Assert.Null(CpuSpecificationMatcher.ValidateField(Product(), quarter, Now));
        Assert.NotNull(CpuSpecificationMatcher.ValidateField(Product(), quarter with { Value = "2024-01-01" }, Now));
        Assert.NotNull(CpuSpecificationMatcher.ValidateField(Product(), quarter with { DatePrecision = null }, Now));
    }

    [Fact]
    public void PowerSemanticsHybridClocksAndConflictsCannotOverwriteGenericFields()
    {
        var current = new CpuSpecification { Cores = 4, PowerWatts = 65, BaseClockGhz = 3.2m };
        Assert.Equal("ExistingValueConflict", CpuSpecificationMatcher.Difference(current, Field()).Decision);
        Assert.Equal("Unchanged", CpuSpecificationMatcher.Difference(current, Field(CpuField.BaseClockGhz, "3.200", "GHz")).Decision);
        foreach (var field in new[] { CpuField.TdpWatts, CpuField.ProcessorBasePowerWatts, CpuField.MaximumTurboPowerWatts,
            CpuField.PerformanceCoreBaseClockGhz, CpuField.EfficiencyCoreBaseClockGhz })
            Assert.Equal("SchemaExtensionRequired", CpuSpecificationMatcher.Difference(current, Field(field, "100", "W")).Decision);
        Assert.Equal(65, current.PowerWatts); Assert.Equal(4, current.Cores);
    }

    [Fact]
    public async Task DryRunReportsMissingFieldsWithoutWritingOrTrackingEvenExactMatches()
    {
        await using var fixture = await Fixture.Create();
        await using var db = fixture.ReadOnlyContext();
        var report = await new CpuSpecificationAnalysis(db, new FixedTime()).RunAsync(new([Product() with { Fields = [Field()] }], []));
        Assert.Equal(2, report.TotalCpus); Assert.Equal(1, report.ExactMatch); Assert.Equal(1, report.NotAssessed);
        Assert.Equal(0, report.NotFound); Assert.Equal(2, report.MissingExistingFields["Cores"]);
        Assert.Equal("ProposedMissingValue", report.Rows[0].Differences[0].Decision);
        Assert.True(report.DatabaseUnchanged); Assert.False(report.ImportSupported); Assert.Equal(0, report.SavedRows);
        Assert.Equal(0, report.After.CpuSpecificationCount); Assert.Empty(db.ChangeTracker.Entries());
        Assert.Equal(1, report.After.PublishedCount); Assert.Equal(1, report.After.BenchmarkCount);
    }

    [Fact]
    public async Task RepeatedAnalysisIsIdempotentAndUnsearchedIsDistinctFromNotFound()
    {
        await using var fixture = await Fixture.Create();
        await using var db = fixture.ReadOnlyContext();
        var service = new CpuSpecificationAnalysis(db, new FixedTime());
        var manifest = new CpuEvidenceManifest([Product()], [new(2, "Completed synthetic manufacturer search; no exact product found.")]);
        var first = await service.RunAsync(manifest); var second = await service.RunAsync(manifest);
        Assert.Equal(first.Before, second.After); Assert.Equal(1, second.NotFound); Assert.Equal(0, second.NotAssessed);
        Assert.Empty(second.Rows[0].Differences); // empty benchmark/spec evidence must not invent values
    }

    [Fact]
    public async Task AmbiguousSourcesAndInvalidEvidenceAreReportedWithoutProposals()
    {
        await using var fixture = await Fixture.Create();
        await using var db = fixture.ReadOnlyContext();
        var service = new CpuSpecificationAnalysis(db, new FixedTime());
        var ambiguous = await service.RunAsync(new([Product(), Product() with { ProductId = "other" }], []));
        Assert.Equal(CpuMatchStatus.ReviewRequired, ambiguous.Rows[0].Status); Assert.Empty(ambiguous.Rows[0].Differences);
        var invalid = await service.RunAsync(new([Product() with { Fields = [Field(value: "bad")] }], []));
        Assert.Equal(CpuMatchStatus.ReviewRequired, invalid.Rows[0].Status); Assert.Single(invalid.Rows[0].ValidationErrors);
        var duplicate = await service.RunAsync(new([Product() with { Fields = [Field(), Field(value: "12")] }], []));
        Assert.Equal(CpuMatchStatus.ReviewRequired, duplicate.Rows[0].Status); Assert.Empty(duplicate.Rows[0].Differences);
    }

    [Fact]
    public async Task DifferentCatalogRecordsSharingModelOrSourceAreNotMerged()
    {
        await using var fixture = await Fixture.Create(duplicateModel: true);
        await using var db = fixture.ReadOnlyContext();
        var report = await new CpuSpecificationAnalysis(db, new FixedTime()).RunAsync(new([Product()], []));
        Assert.Equal(CpuMatchStatus.ReviewRequired, report.Rows[0].Status); Assert.Empty(report.Rows[0].Differences);
    }

    [Fact]
    public async Task CancellationAndUnknownHardwareIdsAreHandled()
    {
        await using var fixture = await Fixture.Create();
        await using var db = fixture.ReadOnlyContext();
        var service = new CpuSpecificationAnalysis(db, new FixedTime());
        var report = await service.RunAsync(new([Product() with { HardwareId = 999 }], []));
        Assert.Equal(999, Assert.Single(report.UnknownManifestHardwareIds)); Assert.Equal(2, report.NotAssessed);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.RunAsync(new([], []), new CancellationToken(true)));
        Assert.Throws<InvalidDataException>(() => CpuSpecificationAnalysis.ValidateManifest(new([], [new(1, "" )])));
    }

    private sealed class FixedTime : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }
    [Fact]
    public async Task DedicatedAnalysisContextRejectsAccidentalWritesAndMultipleStatements()
    {
        await using var fixture = await Fixture.Create();
        await using var db = fixture.ReadOnlyContext();
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Hardware.ExecuteUpdateAsync(s => s.SetProperty(h => h.IsPublished, false)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Database.SqlQueryRaw<int>("SELECT 1 AS Value; SELECT 2 AS Value").ToListAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Database.SqlQueryRaw<int>("SELECT 1 INTO AccidentalTable").ToListAsync());
        Assert.Equal(1, await db.Hardware.CountAsync(h => h.IsPublished));
    }
    private sealed class Fixture(SqliteConnection connection) : IAsyncDisposable
    {
        public PcBenchmarkDbContext ReadOnlyContext() => new(new DbContextOptionsBuilder<PcBenchmarkDbContext>()
            .UseSqlite(connection).AddInterceptors(new SelectOnlyCommandInterceptor()).Options);
        public static async Task<Fixture> Create(bool duplicateModel = false)
        {
            var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
            await using var seed = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlite(connection).Options);
            await seed.Database.EnsureCreatedAsync();
            var brand = new Brand { Name = "Intel" };
            var first = new Hardware { Id = 1, Brand = brand, Model = "Fixture CPU 123K", Slug = "fixture-cpu-1", Kind = HardwareKind.Cpu, IsPublished = true };
            seed.Hardware.AddRange(first, new Hardware { Id = 2, Brand = brand, Model = duplicateModel ? first.Model : "Fixture CPU 456U", Slug = "fixture-cpu-2", Kind = HardwareKind.Cpu },
                new Hardware { Id = 3, Brand = brand, Model = "Fixture GPU", Slug = "fixture-gpu", Kind = HardwareKind.Gpu });
            seed.BenchmarkResults.Add(new BenchmarkResult { HardwareId = 1,
                Source = new BenchmarkSource { Name = "Synthetic source", ReferenceUrl = "https://example.org" },
                Metric = new BenchmarkMetric { Name = "Synthetic metric", Key = "fixture", MeasurementType = "fixture", HardwareKind = HardwareKind.Cpu },
                Scenario = "Fixture", MethodologyVersion = "fixture", Value = 123, IsComparable = false });
            await seed.SaveChangesAsync(); return new(connection);
        }
        public ValueTask DisposeAsync() => connection.DisposeAsync();
    }
}
