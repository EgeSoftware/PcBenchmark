using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Import;
using PcBenchmark.Infrastructure.Services;
using PcBenchmark.Web.Services;

namespace PcBenchmark.Tests;

public sealed class StorageSpecificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
    private static StorageClaim Claim(StorageField f, string value, bool verified = false) => new(f, value,
        StorageSpecificationMatcher.Unit(f), "https://example.invalid/datasheet", Now, verified, verified ? "reviewed-fixture/page-2" : null);
    private static StorageProduct Product(HardwareKind kind = HardwareKind.Ssd, string model = "Drive M.2 500GB", string capacity = "500", string part = "ABC-500") =>
        new("fixture-product", kind, "Acme", model, [part], [Claim(StorageField.CapacityGb, capacity)], []);
    private static StorageDataset Dataset(StorageProduct? product = null, string key = "fixture", bool allowed = false) =>
        new(key, "Synthetic test fixture", "https://example.invalid/source", "Fixture grant", "https://example.invalid/license",
            new('a', 40), new('b', 64), "Fixture attribution", "Explicit fixture fields", Now, allowed, "TestOnly", 1, 0, [product ?? Product()]);
    private static StorageIdentity Identity(HardwareKind kind, string model, string part = "ABC-500") => new(1, kind, "Acme", model, [part], new Dictionary<StorageField, string>());

    [Theory]
    [InlineData("USB 3.0", "USB 3.2 Gen 1")]
    [InlineData("USB 3.1 Gen 1", "USB 3.2 Gen 1")]
    [InlineData("USB 3.1 Gen 2", "USB 3.2 Gen 2")]
    [InlineData("USB 3.2 Gen 2x2", "USB 3.2 Gen 2x2")]
    [InlineData("USB 3.1", null)]
    [InlineData("USB 3.2", null)]
    [InlineData("USB4", "USB4")]
    public void UsbNamesNormalizeOnlyUnambiguousGenerations(string original, string? normalized) =>
        Assert.Equal(normalized, StorageSpecificationMatcher.NormalizeUsb(original));

    [Theory]
    [InlineData("CMK32GX4M2B3200C16", true)]
    [InlineData("MUF-64BB/US", true)]
    [InlineData("ST3000DM008", true)]
    [InlineData("00000000-0000-0000-0000-000000000000", false)]
    [InlineData("<script>1</script>", false)]
    [InlineData("UNKNOWN", false)]
    public void PartNumbersPreserveSuffixAndPunctuation(string part, bool expected) => Assert.Equal(expected, StorageSpecificationMatcher.ValidPart(part));

    [Fact]
    public void RamKitsAndTimingVariantsNeverMerge()
    {
        var product = Product(HardwareKind.Ram, "Memory DDR4 3600 CL18 2x16GB", "32", "RAM-32") with
        { Fields = [Claim(StorageField.CapacityGb, "32"), Claim(StorageField.SpeedMtPerSecond, "3600"), Claim(StorageField.CasLatency, "18"), Claim(StorageField.ModuleCount, "2"), Claim(StorageField.ModuleCapacityGb, "16")] };
        var wrong = StorageSpecificationMatcher.Match(Identity(HardwareKind.Ram, "Memory DDR4 3200 C16 4x8GB", "RAM-32"), Dataset(product), Now);
        Assert.Equal(StorageMatchStatus.ReviewRequired, wrong.Status); Assert.Empty(wrong.PotentialFields);
        Assert.Equal(StorageMatchStatus.ExactMatch, StorageSpecificationMatcher.Match(Identity(HardwareKind.Ram, "Memory DDR4 3600 CL18 2x16GB", "RAM-32"), Dataset(product), Now).Status);
    }
    [Theory]
    [InlineData("1000", "Drive M.2 1TB")]
    [InlineData("500", "Drive M.2 1TB")]
    public void SsdCapacityMismatchBlocksEvenAnIdenticalPartNumber(string capacity, string sourceModel)
    {
        var result = StorageSpecificationMatcher.Match(Identity(HardwareKind.Ssd, "Drive M.2 500GB"), Dataset(Product(model: sourceModel, capacity: capacity)), Now);
        Assert.Equal(StorageMatchStatus.ReviewRequired, result.Status); Assert.Empty(result.PotentialFields);
    }
    [Fact]
    public void HddCapacityAndRpmAreIndependentVariantChecks()
    {
        var p = Product(HardwareKind.Hdd, "Archive 2TB 7200RPM", "2000") with { Fields = [Claim(StorageField.CapacityGb, "2000"), Claim(StorageField.Rpm, "7200")] };
        Assert.Equal(StorageMatchStatus.ReviewRequired, StorageSpecificationMatcher.Match(Identity(HardwareKind.Hdd, "Archive 2TB 5400RPM"), Dataset(p), Now).Status);
        Assert.Equal(StorageMatchStatus.ExactMatch, StorageSpecificationMatcher.Match(Identity(HardwareKind.Hdd, "Archive 2TB 7200RPM"), Dataset(p), Now).Status);
    }
    [Fact]
    public void BrandCategoryAndDuplicateSourceIdentitiesCannotBeBypassedByPartNumber()
    {
        var source = Dataset();
        Assert.Equal(StorageMatchStatus.NotFound, StorageSpecificationMatcher.Match(Identity(HardwareKind.Hdd, "Drive M.2 500GB"), source, Now).Status);
        Assert.Equal(StorageMatchStatus.NotFound, StorageSpecificationMatcher.Match(Identity(HardwareKind.Ssd, "Drive M.2 500GB") with { Brand = "Other" }, source, Now).Status);
        var duplicate = source with { Products = [Product(), Product() with { Id = "duplicate" }] };
        Assert.Equal(StorageMatchStatus.ReviewRequired, StorageSpecificationMatcher.Match(Identity(HardwareKind.Ssd, "Drive M.2 500GB"), duplicate, Now).Status);
    }
    [Theory]
    [InlineData(StorageField.CapacityGb, "-1", "GB")]
    [InlineData(StorageField.SpeedMtPerSecond, "6000", "MHz")]
    [InlineData(StorageField.Voltage, "99", "V")]
    [InlineData(StorageField.UsbStandard, "USB 3.1", null)]
    public void InvalidFieldsAreRejected(StorageField field, string value, string? unit)
    {
        var kind = field == StorageField.UsbStandard ? HardwareKind.Usb : HardwareKind.Ram;
        Assert.NotNull(StorageSpecificationMatcher.Validate(new(field, value, unit, "https://example.invalid/source", Now), kind, Now));
    }
    [Fact]
    public async Task JsonAndCsvReadersKeepNullsAndCannotAuthorizeImport()
    {
        var dir = Path.Combine(Path.GetTempPath(), "PcBenchmark-StorageTests-" + Guid.NewGuid()); Directory.CreateDirectory(dir);
        try
        {
            var json = Path.Combine(dir, "reviewed.json"); var csv = Path.Combine(dir, "reviewed.csv");
            await File.WriteAllTextAsync(json, JsonSerializer.Serialize(new[] { Product() }, new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } }));
            await File.WriteAllTextAsync(csv, "Id,Kind,Brand,Model,PartNumber,Field,Value,Unit,SourceUrl,ObservedAt\r\nfixture-product,Ssd,Acme,\"Drive, M.2 500GB\",ABC-500,CapacityGb,500,GB,https://example.invalid/datasheet,2026-10-01\r\n");
            var j = await StorageDatasetReader.ReadAsync(new("reviewed-json", json, new('a', 40)));
            var c = await StorageDatasetReader.ReadAsync(new("reviewed-csv", csv, new('a', 40)));
            Assert.False(j.ImportAllowed); Assert.False(c.ImportAllowed); Assert.Single(j.Products.Single().Fields);
            Assert.Equal("Drive, M.2 500GB", c.Products.Single().Model); Assert.False(c.Products.Single().Fields.Single().Verified);
            Assert.DoesNotContain(j.Products.Single().Fields, f => f.Field == StorageField.ReadMegabytesPerSecond);
            await File.WriteAllTextAsync(json, "[{\"Id\":\"x\",\"Id\":\"y\"}]");
            await Assert.ThrowsAsync<InvalidDataException>(() => StorageDatasetReader.ReadAsync(new("reviewed-json", json, new('a', 40))));
            await File.WriteAllTextAsync(csv, "Id,Kind,Brand,Model,PartNumber,Field,Value,Unit,SourceUrl,ObservedAt\n\"unclosed");
            await Assert.ThrowsAsync<InvalidDataException>(() => StorageDatasetReader.ReadAsync(new("reviewed-csv", csv, new('a', 40))));
        }
        finally { Directory.Delete(dir, true); }
    }
    [Fact]
    public async Task NativeAdaptersDoNotInventRpmUsbOrMtpsFromNames()
    {
        var dir = Path.Combine(Path.GetTempPath(), "PcBenchmark-StorageNative-" + Guid.NewGuid()); Directory.CreateDirectory(dir);
        try
        {
            var memory = Path.Combine(dir, "memory.json");
            await File.WriteAllTextAsync(memory, "[{\"name\":\"Corsair Memory 32 GB\",\"speed\":[4,3200],\"modules\":[2,16],\"cas_latency\":16}]");
            var d = await StorageDatasetReader.ReadAsync(new("docyx", memory, new('a', 40)));
            Assert.Contains(d.Products.Single().Fields, f => f.Field == StorageField.ReportedSpeedMhz && f.Unit == "MHz");
            Assert.DoesNotContain(d.Products.Single().Fields, f => f.Field == StorageField.SpeedMtPerSecond);
            var csv = Path.Combine(dir, "memory.csv");
            await File.WriteAllTextAsync(csv, "name,price,speed,modules,price_per_gb,color,first_word_latency,cas_latency\nCorsair Memory 32 GB,,\"4,3200\",\"2,16\",,Black,,16\n");
            var csvDataset = await StorageDatasetReader.ReadAsync(new("docyx", csv, new('a', 40)));
            Assert.Equal(d.Products.Single().Fields.Select(f => (f.Field, f.Value, f.Unit)), csvDataset.Products.Single().Fields.Select(f => (f.Field, f.Value, f.Unit)));
            Assert.Contains("/data/csv/memory.csv", csvDataset.Products.Single().Fields.First().SourceUrl);
            var storageDir = Path.Combine(dir, "Storage"); Directory.CreateDirectory(storageDir);
            await File.WriteAllTextAsync(Path.Combine(storageDir, "hdd.json"), "{\"opendb_id\":\"fixture-hdd\",\"capacity\":2000,\"storage_type\":\"HDD\",\"interface\":\"SATA 6.0 Gb/s\",\"metadata\":{\"name\":\"Drive 2TB 7200RPM\",\"manufacturer\":\"Acme\",\"part_numbers\":[\"ABC-2TB\"]}}");
            var b = await StorageDatasetReader.ReadAsync(new("buildcores", storageDir, new('a', 40)));
            Assert.DoesNotContain(b.Products.Single().Fields, f => f.Field == StorageField.Rpm);
            Assert.DoesNotContain(b.Products, p => p.Kind == HardwareKind.Usb);
            var external = Path.Combine(dir, "external-hard-drive.json");
            await File.WriteAllTextAsync(external, "[{\"name\":\"Samsung External SSD\",\"type\":\"Portable\",\"capacity\":1000,\"interface\":\"USB Type-C 3.2 Gen 2\"}]");
            var excluded = await StorageDatasetReader.ReadAsync(new("docyx", external, new('a', 40)));
            Assert.Empty(excluded.Products); Assert.Equal(1, excluded.ExcludedRecords);
        }
        finally { Directory.Delete(dir, true); }
    }
    [Fact]
    public async Task DryRunIsReadOnlyAndCrossSourceConflictsRequireReview()
    {
        await using var fixture = await DbFixture.Create(); var service = new StorageSpecificationEnrichment(fixture.Db);
        var one = Dataset(); var two = Dataset(Product() with { Fields = [Claim(StorageField.CapacityGb, "500"), Claim(StorageField.ReadMegabytesPerSecond, "3500")] }, "second");
        one = one with { Products = [Product() with { Fields = [Claim(StorageField.CapacityGb, "500"), Claim(StorageField.ReadMegabytesPerSecond, "3000")] }] };
        var before = await fixture.Db.Hardware.Select(h => new { h.Model, h.IsPublished }).ToListAsync();
        var result = await service.AnalyzeAsync([one, two]);
        Assert.True(result.DatabaseUnchanged); Assert.Equal(0, result.UniqueExactHardware);
        Assert.All(result.Rows, r => Assert.Equal(StorageMatchStatus.ReviewRequired, r.Status));
        Assert.Empty(await fixture.Db.StorageFieldObservations.ToListAsync()); Assert.Empty(await fixture.Db.Set<SsdSpecification>().ToListAsync());
        Assert.Equal(before, await fixture.Db.Hardware.Select(h => new { h.Model, h.IsPublished }).ToListAsync());
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task UnapprovedAndUnverifiedSourcesCannotWrite(bool separateApproval, bool sourceAllowed)
    {
        await using var fixture = await DbFixture.Create(); var service = new StorageSpecificationEnrichment(fixture.Db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ImportApprovedAsync([Dataset(allowed: sourceAllowed)], separateApproval));
        Assert.Empty(await fixture.Db.StorageFieldObservations.ToListAsync()); Assert.Empty(await fixture.Db.Set<SsdSpecification>().ToListAsync());
    }
    [Fact]
    public async Task ApprovedImportIsIdempotentAndNeverChangesPublicationOrBenchmark()
    {
        await using var fixture = await DbFixture.Create(); var service = new StorageSpecificationEnrichment(fixture.Db);
        var data = Dataset(Product() with { Fields = [Claim(StorageField.CapacityGb, "500", true), Claim(StorageField.ReadMegabytesPerSecond, "3500", true)] }, allowed: true);
        await fixture.Authorize(data);
        var first = await service.ImportApprovedAsync([data], true, 1); var second = await service.ImportApprovedAsync([data], true, 1);
        Assert.Equal(2, first.InsertedObservations); Assert.Equal(0, second.InsertedObservations); Assert.Equal(2, second.UnchangedObservations);
        Assert.Equal(2, await fixture.Db.StorageFieldObservations.CountAsync()); Assert.False((await fixture.Db.Hardware.SingleAsync()).IsPublished);
        var spec = await fixture.Db.Set<SsdSpecification>().SingleAsync(); Assert.Equal(500, spec.CapacityGb); Assert.Equal(3500, spec.ReadMegabytesPerSecond); Assert.Null(spec.WriteMegabytesPerSecond);
        var benchmark = await fixture.Db.BenchmarkResults.SingleAsync();
        Assert.Equal(123.45m, benchmark.Value); Assert.Equal(7, benchmark.Rank); Assert.Equal(321, benchmark.SampleCount); Assert.False(benchmark.IsComparable);
    }
    [Fact]
    public async Task VerifiedRightsDoNotPermitUnverifiedFieldsOrWrongCapacity()
    {
        await using var fixture = await DbFixture.Create(); var service = new StorageSpecificationEnrichment(fixture.Db);
        var data = Dataset(allowed: true); await fixture.Authorize(data);
        var result = await service.ImportApprovedAsync([data], true); Assert.Equal(0, result.InsertedObservations); Assert.NotEmpty(result.Errors);
        var wrong = data with { Products = [Product(capacity: "1000") with { Fields = [Claim(StorageField.CapacityGb, "1000", true)] }] };
        var blocked = await service.ImportApprovedAsync([wrong], true); Assert.Equal(0, blocked.InsertedObservations);
        Assert.Empty(await fixture.Db.Set<SsdSpecification>().ToListAsync());
    }
    [Fact]
    public async Task SnapshotPermissionCannotBeReusedForAnotherHash()
    {
        await using var fixture = await DbFixture.Create(); var source = Dataset(allowed: true); await fixture.Authorize(source);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new StorageSpecificationEnrichment(fixture.Db).ImportApprovedAsync([source with { DatasetSha256 = new('c', 64) }], true));
    }
    [Fact]
    public async Task EquivalentSourcesCountOneHardwareAndOneField()
    {
        await using var fixture = await DbFixture.Create();
        var report = await new StorageSpecificationEnrichment(fixture.Db).AnalyzeAsync([Dataset(), Dataset(key: "second")]);
        Assert.Equal(1, report.UniqueExactHardware); Assert.Equal(1, report.PotentialUniqueFields);
        Assert.Equal(2, report.Rows.Count(r => r.Status == StorageMatchStatus.ExactMatch));
        Assert.Empty(fixture.Db.ChangeTracker.Entries());
    }
    [Fact]
    public async Task DuplicateFieldsAreReviewRequiredAndCancellationDoesNotWrite()
    {
        await using var fixture = await DbFixture.Create(); var service = new StorageSpecificationEnrichment(fixture.Db);
        var duplicate = Dataset(Product() with { Fields = [Claim(StorageField.CapacityGb, "500"), Claim(StorageField.CapacityGb, "500")] });
        var report = await service.AnalyzeAsync([duplicate]); Assert.Equal(StorageMatchStatus.ReviewRequired, report.Rows.Single().Status);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.AnalyzeAsync([Dataset()], new CancellationToken(true)));
        Assert.Empty(await fixture.Db.StorageFieldObservations.ToListAsync());
    }
    [Theory]
    [InlineData(HardwareKind.Hdd)]
    [InlineData(HardwareKind.Usb)]
    public async Task HddUsbNullableProjectionsUseExistingHardwareIdAndAreIdempotent(HardwareKind kind)
    {
        await using var fixture = await DbFixture.Create();
        var hardware = await fixture.Db.Hardware.SingleAsync(); hardware.Kind = kind; hardware.Model = "Storage 500GB";
        await fixture.Db.SaveChangesAsync(); fixture.Db.ChangeTracker.Clear();
        var fields = kind == HardwareKind.Hdd ? new[] { Claim(StorageField.CapacityGb, "500", true), Claim(StorageField.Rpm, "7200", true) } :
            [Claim(StorageField.CapacityGb, "500", true), Claim(StorageField.UsbStandardOriginal, "USB 3.0", true), Claim(StorageField.UsbStandard, "USB 3.2 Gen 1", true), Claim(StorageField.DeviceClass, "Flash", true)];
        var data = Dataset(Product(kind, "Storage 500GB") with { Fields = fields }, allowed: true); await fixture.Authorize(data);
        var service = new StorageSpecificationEnrichment(fixture.Db); var first = await service.ImportApprovedAsync([data], true);
        var second = await service.ImportApprovedAsync([data], true); Assert.Equal(fields.Length, first.InsertedObservations); Assert.Equal(0, second.InsertedObservations);
        Assert.Equal(1, await fixture.Db.Hardware.CountAsync()); Assert.False((await fixture.Db.Hardware.SingleAsync()).IsPublished);
        if (kind == HardwareKind.Hdd)
        { var spec = await fixture.Db.HddSpecifications.SingleAsync(); Assert.Equal(1, spec.HardwareId); Assert.Equal(7200, spec.Rpm); Assert.Null(spec.ReadMegabytesPerSecond); }
        else
        { var spec = await fixture.Db.UsbSpecifications.SingleAsync(); Assert.Equal(1, spec.HardwareId); Assert.Equal("USB 3.0", spec.UsbStandardOriginal); Assert.Equal("USB 3.2 Gen 1", spec.UsbStandard); Assert.Equal("Flash", spec.DeviceClass); Assert.Null(spec.WriteMegabytesPerSecond); }
    }
    [Fact]
    public void UsbNormalizedClaimRequiresOriginalDesignation()
    {
        var p = Product(HardwareKind.Usb, "Flash 500GB") with { Fields = [Claim(StorageField.CapacityGb, "500"), Claim(StorageField.UsbStandard, "USB 3.2 Gen 1")] };
        var match = StorageSpecificationMatcher.Match(Identity(HardwareKind.Usb, "Flash 500GB"), Dataset(p), Now);
        Assert.Equal(StorageMatchStatus.ReviewRequired, match.Status); Assert.Empty(match.PotentialFields);
    }
    [Fact]
    public async Task LateProvenanceConflictRollsBackEarlierBatchAndMaterializedValues()
    {
        await using var fixture = await DbFixture.Create();
        var data = Dataset(Product() with { Fields = [Claim(StorageField.CapacityGb, "500", true), Claim(StorageField.ReadMegabytesPerSecond, "3500", true)] }, allowed: true);
        await fixture.Authorize(data);
        fixture.Db.StorageFieldObservations.Add(new() { HardwareId = 1, SourceId = (await fixture.Db.SpecificationDataSources.SingleAsync()).Id,
            ProductId = "fixture-product", Field = StorageField.ReadMegabytesPerSecond, Value = "3000", Unit = "MB/s", SourceUrl = "https://example.invalid/source",
            ObservedAt = Now, Verified = false, VerificationReference = "Unverified fixture", IdentityEvidence = "Fixture" });
        await fixture.Db.SaveChangesAsync(); fixture.Db.ChangeTracker.Clear();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new StorageSpecificationEnrichment(fixture.Db).ImportApprovedAsync([data], true, 1));
        fixture.Db.ChangeTracker.Clear(); Assert.Equal(1, await fixture.Db.StorageFieldObservations.CountAsync()); Assert.Empty(await fixture.Db.Set<SsdSpecification>().ToListAsync());
        Assert.False((await fixture.Db.Hardware.SingleAsync()).IsPublished); Assert.Equal(123.45m, (await fixture.Db.BenchmarkResults.SingleAsync()).Value);
    }
    [Fact]
    public void ViewRowsHideUnverifiedUnlicensedAndConflictingEvidence()
    {
        var h = new Hardware { Id = 1, Kind = HardwareKind.Hdd, Model = "Drive 2TB 7200RPM", Slug = "fixture" };
        Assert.All(SpecificationRows.For(h, h.Kind), r => Assert.Null(r.Value));
        var source = ApprovedSource(Dataset());
        StorageFieldObservation Observation(string value, bool verified = true) => new() { HardwareId = 1, SourceId = 1, Source = source, ProductId = "fixture", Field = StorageField.Rpm,
            Value = value, Unit = "RPM", SourceUrl = "https://example.invalid/source", ObservedAt = Now, Verified = verified, VerificationReference = "fixture", IdentityEvidence = "fixture" };
        h.StorageFields = [Observation("7200", false)]; Assert.Null(SpecificationRows.For(h, h.Kind).Single(r => r.ResourceKey == "Rpm").Value);
        h.StorageFields = [Observation("7200")]; Assert.Equal("7200 RPM", SpecificationRows.For(h, h.Kind).Single(r => r.ResourceKey == "Rpm").Value);
        h.StorageFields = [Observation("7200"), Observation("5400")]; Assert.Null(SpecificationRows.For(h, h.Kind).Single(r => r.ResourceKey == "Rpm").Value);
        source.ImportAllowed = false; h.StorageFields = [Observation("7200")]; Assert.Null(SpecificationRows.For(h, h.Kind).Single(r => r.ResourceKey == "Rpm").Value);
    }
    private static SpecificationDataSource ApprovedSource(StorageDataset d) => new() { Key = d.SourceKey, Name = d.Name, SourceUrl = d.RepositoryUrl, License = d.License,
        LicenseUrl = d.LicenseUrl, Revision = d.Revision, DatasetSha256 = d.DatasetSha256, Attribution = d.Attribution, Changes = d.Changes,
        ImportAllowed = true, CommercialReuseVerified = true, UpstreamRightsVerified = true, PermissionReference = "Synthetic test permission", RightsReviewedAt = Now };
    private sealed class DbFixture(SqliteConnection connection, PcBenchmarkDbContext db) : IAsyncDisposable
    {
        public PcBenchmarkDbContext Db => db;
        public static async Task<DbFixture> Create()
        {
            var c = new SqliteConnection("Data Source=:memory:"); await c.OpenAsync();
            var db = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlite(c).Options);
            await db.Database.EnsureCreatedAsync();
            db.Hardware.Add(new() { Id = 1, Brand = new() { Name = "Acme" }, Kind = HardwareKind.Ssd, Model = "Drive M.2 500GB", Slug = "fixture", IsPublished = false, UpdatedAt = Now });
            db.BenchmarkResults.Add(new() { HardwareId = 1, Source = new() { Name = "Synthetic source", ReferenceUrl = "https://example.invalid/benchmark" },
                Metric = new() { Key = "fixture", Name = "Synthetic metric", HardwareKind = HardwareKind.Ssd, MeasurementType = "Fixture" },
                Scenario = "Fixture", MethodologyVersion = "Fixture", Value = 123.45m, Rank = 7, SampleCount = 321, IsComparable = false, ObservedAt = Now, UpdatedAt = Now });
            await db.SaveChangesAsync(); db.ChangeTracker.Clear(); return new(c, db);
        }
        public async Task Authorize(StorageDataset d) { db.SpecificationDataSources.Add(ApprovedSource(d)); await db.SaveChangesAsync(); db.ChangeTracker.Clear(); }
        public async ValueTask DisposeAsync() { await db.DisposeAsync(); await connection.DisposeAsync(); }
    }
}
