using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Import;
using PcBenchmark.Infrastructure.Services;

namespace PcBenchmark.Tests;

public sealed class HardwareExpansionTests
{
    private static readonly string Revision = new('a', 40);
    private static VerifiedValue<T> V<T>(T value) => new(value, "https://manufacturer.invalid/spec", "reviewed-8", DateTimeOffset.UtcNow.AddDays(-1));
    private static Hardware H(int id, HardwareKind kind, bool published = true) => new() { Id = id, Kind = kind, Model = "Model " + id,
        Slug = "model-" + id, Brand = new() { Name = "Brand " + id }, IsPublished = published, UpdatedAt = DateTimeOffset.UnixEpoch };
    private static ExpansionClaim Claim(string field, object value, bool verified = false) => new(field, JsonSerializer.SerializeToElement(value),
        "https://manufacturer.invalid/spec", DateTimeOffset.UtcNow.AddDays(-1), verified, verified ? "field-review-8" : null);
    private static ExpansionProduct Product(string id = "board-1", string model = "B650 WiFi", string[]? parts = null, string? variant = null) =>
        new(id, HardwareKind.Motherboard, "MSI", model, variant, parts ?? [], [Claim("Socket", "AM5")]);
    private static ExpansionDataset Dataset(params ExpansionProduct[] products) => new("exchange:expansion", "https://manufacturer.invalid/data", Revision,
        new('B', 64), "ReviewedLicense", "https://manufacturer.invalid/license", "Manufacturer; changes described", "Reviewed", false, products);
    private static async Task<PcBenchmarkDbContext> Db()
    {
        var db = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlite("Data Source=:memory:").Options);
        await db.Database.OpenConnectionAsync(); await db.Database.EnsureCreatedAsync(); return db;
    }
    private static SpecificationDataSource Permission(ExpansionDataset data, bool allowed = true) => new()
    {
        Key = data.SourceKey, Name = "Reviewed source", SourceUrl = data.SourceUrl, License = data.License, LicenseUrl = data.LicenseUrl,
        Revision = data.Revision, DatasetSha256 = data.Sha256, Attribution = data.Attribution, Changes = "Explicit fields only",
        ImportAllowed = allowed, CommercialReuseVerified = allowed, UpstreamRightsVerified = allowed, PermissionReference = allowed ? "rights-review-8" : null,
        RightsReviewedAt = allowed ? DateTimeOffset.UtcNow.AddDays(-1) : null
    };
    [Theory]
    [InlineData(HardwareKind.Cpu, 0)][InlineData(HardwareKind.Gpu, 1)][InlineData(HardwareKind.Ram, 2)][InlineData(HardwareKind.Ssd, 3)]
    [InlineData(HardwareKind.Motherboard, 4)][InlineData(HardwareKind.Hdd, 5)][InlineData(HardwareKind.Usb, 6)]
    [InlineData(HardwareKind.PowerSupply, 7)][InlineData(HardwareKind.Case, 8)][InlineData(HardwareKind.CpuCooler, 9)]
    public void KindIdsAreStableAndAppended(HardwareKind kind, int expected) => Assert.Equal(expected, (int)kind);

    [Theory]
    [InlineData(HardwareKind.Motherboard)][InlineData(HardwareKind.PowerSupply)][InlineData(HardwareKind.Case)][InlineData(HardwareKind.CpuCooler)]
    public async Task NullableSpecificationsRoundTripAndSqlMappingsHaveHardwareForeignKey(HardwareKind kind)
    {
        await using var db = await Db(); var hardware = H(1, kind); db.Add(hardware); await db.SaveChangesAsync();
        var type = HardwareExpansionRules.SpecificationType(kind)!; var spec = Activator.CreateInstance(type)!;
        type.GetProperty("HardwareId")!.SetValue(spec, 1); db.Add(spec); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var read = (await db.FindAsync(type, 1))!;
        Assert.All(type.GetProperties().Where(p => p.Name != "HardwareId"), p => Assert.Null(p.GetValue(read)));
        var mapping = db.Model.FindEntityType(type)!;
        Assert.Single(mapping.GetForeignKeys()); Assert.Equal("HardwareId", Assert.Single(mapping.FindPrimaryKey()!.Properties).Name);
        using var sql = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlServer().Options);
        var script = sql.Database.GenerateCreateScript(); Assert.Contains(mapping.GetTableName()!, script);
        Assert.Equal("MotherboardSpecification", sql.Model.FindEntityType(typeof(MotherboardSpecification))!.GetTableName());
    }
    [Fact]
    public async Task ExplicitArraysBooleansAndDecimalsRoundTrip()
    {
        await using var db = await Db(); db.AddRange(H(1, HardwareKind.Motherboard), H(2, HardwareKind.Case), H(3, HardwareKind.CpuCooler), H(4, HardwareKind.PowerSupply));
        db.AddRange(new MotherboardSpecification { HardwareId = 1, WifiSupport = false, SupportedMemorySpeeds = [4800, 6000], M2SlotCount = 0 },
            new CaseSpecification { HardwareId = 2, SupportedMotherboardFormFactors = ["ATX", "mATX"], DriveBays25 = 0, RadiatorSupport = ["Top:240mm"] },
            new CpuCoolerSpecification { HardwareId = 3, SupportedSockets = ["AM5"], NoiseLevelDb = 24.80m },
            new PowerSupplySpecification { HardwareId = 4, Pcie12VhpwrSupport = false, RatedPowerWatts = 750 });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Assert.Equal(new[] { 4800, 6000 }, (await db.MotherboardSpecifications.SingleAsync()).SupportedMemorySpeeds);
        Assert.False((await db.MotherboardSpecifications.SingleAsync()).WifiSupport);
        Assert.Equal(24.80m, (await db.CpuCoolerSpecifications.SingleAsync()).NoiseLevelDb);
        Assert.Equal(new[] { "ATX", "mATX" }, (await db.CaseSpecifications.SingleAsync()).SupportedMotherboardFormFactors);
    }
    [Fact]
    public void MigrationIsAdditiveAndNeverChangesExistingHardwareBenchmarksOrPublication()
    {
        var migration = new PcBenchmark.Infrastructure.Migrations.AddHardwareExpansionSpecifications();
        var operations = migration.UpOperations;
        Assert.DoesNotContain(operations, o => o is Microsoft.EntityFrameworkCore.Migrations.Operations.UpdateDataOperation
            or Microsoft.EntityFrameworkCore.Migrations.Operations.DeleteDataOperation or Microsoft.EntityFrameworkCore.Migrations.Operations.InsertDataOperation
            or Microsoft.EntityFrameworkCore.Migrations.Operations.DropTableOperation or Microsoft.EntityFrameworkCore.Migrations.Operations.AlterColumnOperation);
        var columns = operations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.AddColumnOperation>().ToArray();
        Assert.Equal(9, columns.Length); Assert.All(columns, c => { Assert.Equal("MotherboardSpecification", c.Table); Assert.True(c.IsNullable); });
        Assert.Equal(5, operations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.CreateTableOperation>().Count());
    }
    [Theory]
    [InlineData("unique", ExpansionMatchStatus.ExactMatch)][InlineData("missing", ExpansionMatchStatus.NotFound)]
    [InlineData("source-duplicate", ExpansionMatchStatus.ReviewRequired)][InlineData("sql-duplicate", ExpansionMatchStatus.ReviewRequired)]
    [InlineData("part-conflict", ExpansionMatchStatus.ReviewRequired)][InlineData("variant", ExpansionMatchStatus.ReviewRequired)]
    [InlineData("part-only", ExpansionMatchStatus.ReviewRequired)]
    public void IdentityMatchingNeverMergesAmbiguousModelsOrVariants(string scenario, ExpansionMatchStatus expected)
    {
        var p = Product(parts: ["ABC-123"], variant: scenario == "variant" ? "White" : null);
        ExpansionIdentity[] sql = [new(1, HardwareKind.Motherboard, "MSI", scenario == "part-only" ? "Different model" : "MSI B650 WiFi", scenario == "part-conflict" ? ["OTHER-123"] : ["ABC-123"])];
        if (scenario == "missing") sql = [];
        if (scenario == "sql-duplicate") sql = [sql[0], sql[0] with { Id = 2 }];
        ExpansionProduct[] source = scenario == "source-duplicate" ? [p, p with { Id = "other" }] : [p];
        Assert.Equal(expected, HardwareExpansionMatcher.Match(p, sql, source).Status);
    }
    [Fact]
    public async Task JsonAndCsvExchangeReadersStripSelfReportedPermissionsAndPreserveNulls()
    {
        var folder = Path.Combine(Path.GetTempPath(), "stage8-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        try
        {
            var jsonFile = Path.Combine(folder, "parts.json"); var csvFile = Path.Combine(folder, "parts.csv");
            var p = Product() with { Fields = [Claim("Socket", "AM5", true)] };
            var options = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };
            await File.WriteAllTextAsync(jsonFile, JsonSerializer.Serialize(new[] { p }, options));
            var j = await HardwareExpansionDatasetReader.ReadAsync(new("exchange", jsonFile, Revision));
            Assert.False(j.ImportAllowed); Assert.False(Assert.Single(Assert.Single(j.Products).Fields).Verified);
            string Quote(string v) => "\"" + v.Replace("\"", "\"\"") + "\"";
            var line = string.Join(',', new[] { p.Id, "Motherboard", p.Brand, p.Model, "", "[]", JsonSerializer.Serialize(p.Fields, options) }.Select(Quote));
            await File.WriteAllTextAsync(csvFile, "Id,Kind,Brand,Model,Variant,PartNumbersJson,FieldsJson\n" + line + "\n");
            var csv = await HardwareExpansionDatasetReader.ReadAsync(new("exchange", csvFile, Revision));
            Assert.False(csv.ImportAllowed); Assert.False(Assert.Single(Assert.Single(csv.Products).Fields).Verified);
            Assert.Equal("AM5", csv.Products[0].Fields[0].Value.GetString()); Assert.Equal(64, csv.Sha256.Length);
            await File.WriteAllTextAsync(jsonFile, JsonSerializer.Serialize(new[] { p, p }, options));
            await Assert.ThrowsAsync<InvalidDataException>(() => HardwareExpansionDatasetReader.ReadAsync(new("exchange", jsonFile, Revision)));
            await File.WriteAllTextAsync(jsonFile, "[{\"Id\":\"a\",\"Id\":\"b\"}]");
            await Assert.ThrowsAsync<InvalidDataException>(() => HardwareExpansionDatasetReader.ReadAsync(new("exchange", jsonFile, Revision)));
        }
        finally { Directory.Delete(folder, true); }
    }
    [Theory]
    [InlineData("iblessi")][InlineData("docyx")][InlineData("buildcores")]
    public async Task RealAdaptersUseOnlyExplicitSpecsAndDenyImport(string adapter)
    {
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var text = adapter switch
        {
            "iblessi" => "{\"motherboard\":[{\"id\":\"mb\",\"vendor\":\"MSI\",\"model\":\"B650\",\"socket\":\"AM5\",\"ram_type\":\"DDR5\",\"ram_slots\":4,\"m2_slots\":2}]}",
            "docyx" => "[{\"name\":\"MSI B650\",\"socket\":\"AM5\",\"memory_slots\":4,\"max_memory\":192}]",
            _ => "{\"opendb_id\":\"mb\",\"socket\":\"AM5\",\"memory\":{\"ram_type\":\"DDR5\",\"slots\":4},\"metadata\":{\"manufacturer\":\"MSI\",\"name\":\"B650\",\"part_numbers\":[\"ABC-123\"]}}"
        };
        try
        {
            await File.WriteAllTextAsync(file, text);
            var dataset = await HardwareExpansionDatasetReader.ReadAsync(new(adapter, file, Revision, HardwareKind.Motherboard));
            Assert.False(dataset.ImportAllowed); var product = Assert.Single(dataset.Products);
            Assert.Contains(product.Fields, f => f.Field == "Socket"); Assert.DoesNotContain(product.Fields, f => f.Field == "BiosSupportedCpuIds");
            Assert.All(product.Fields, f => Assert.False(f.Verified));
        }
        finally { File.Delete(file); }
    }
    [Fact]
    public async Task DryRunAuditsHardwareBenchmarksPublicationAndSpecsWithoutWrites()
    {
        await using var db = await Db(); var board = H(1, HardwareKind.Motherboard); board.Brand.Name = "MSI"; board.Model = "B650 WiFi";
        db.Add(board); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var service = new HardwareExpansionImportService(db); var data = Dataset(Product(), Product("board-2", "Other"));
        var report = await service.DryRunAsync([data]);
        Assert.True(report.DatabaseUnchanged); Assert.Equal(0, report.SavedRows); Assert.Equal(1, report.Before.HardwareCount);
        Assert.Equal(1, report.Sources[0].ExactMatch); Assert.Equal(1, report.Sources[0].NotFound);
        Assert.Empty(db.ChangeTracker.Entries()); Assert.Equal(0, await db.HardwareSpecificationEvidence.CountAsync());
    }
    [Theory]
    [InlineData("no-approval")][InlineData("dataset-denied")][InlineData("source-denied")][InlineData("hash")]
    [InlineData("upstream")][InlineData("future-review")][InlineData("unverified-field")]
    public async Task ImportsAreBlockedUntilExactRightsAndFieldReviewsExist(string scenario)
    {
        await using var db = await Db(); var p = Product() with { Fields = [Claim("Socket", "AM5", scenario != "unverified-field")] };
        var data = Dataset(p) with { ImportAllowed = scenario != "dataset-denied" }; var rights = Permission(data, scenario != "source-denied");
        if (scenario == "hash") rights.DatasetSha256 = new('C', 64);
        if (scenario == "upstream") { rights.UpstreamRightsVerified = false; rights.ImportAllowed = false; }
        if (scenario == "future-review") rights.RightsReviewedAt = DateTimeOffset.UtcNow.AddDays(1);
        db.Add(rights); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new HardwareExpansionImportService(db).ImportApprovedAsync(data,
            scenario != "no-approval", [new(p.Id, "msi-b650-wifi", "identity-review-8")]));
        db.ChangeTracker.Clear(); Assert.Equal(0, await db.Hardware.CountAsync()); Assert.Equal(0, await db.HardwareSpecificationEvidence.CountAsync());
    }
    [Fact]
    public async Task ApprovedSyntheticOnboardingIsIdempotentUnpublishedBenchmarkFreeAndNeverOverwrites()
    {
        await using var db = await Db(); var p = Product() with { Fields = [Claim("Socket", "AM5", true)] };
        var data = Dataset(p) with { ImportAllowed = true }; db.Add(Permission(data)); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var service = new HardwareExpansionImportService(db);
        var first = await service.ImportApprovedAsync(data, true, [new(p.Id, "msi-b650-wifi", "identity-review-8")]);
        db.ChangeTracker.Clear(); var before = await service.AuditAsync(); var second = await service.ImportApprovedAsync(data, true);
        Assert.Equal(1, first.CreatedHardware); Assert.Equal(1, first.InsertedEvidence); Assert.Equal(0, second.CreatedHardware); Assert.Equal(1, second.UnchangedEvidence);
        Assert.False((await db.Hardware.SingleAsync()).IsPublished); Assert.Equal(0, await db.BenchmarkResults.CountAsync());
        Assert.Equal("AM5", (await db.MotherboardSpecifications.SingleAsync()).Socket); Assert.Single(await db.HardwareSpecificationProductReferences.ToListAsync());
        Assert.Equal(before.HardwareHash, (await service.AuditAsync()).HardwareHash);
        db.ChangeTracker.Clear();
        var conflict = data with { Products = [p with { Fields = [Claim("Socket", "LGA1700", true)] }] };
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ImportApprovedAsync(conflict, true));
        db.ChangeTracker.Clear(); Assert.Equal("AM5", (await db.MotherboardSpecifications.SingleAsync()).Socket);
    }
    [Theory]
    [InlineData("motherboard", HardwareKind.Motherboard)][InlineData("psu", HardwareKind.PowerSupply)]
    [InlineData("case", HardwareKind.Case)][InlineData("cooler", HardwareKind.CpuCooler)]
    public async Task BuilderCatalogAndDetailsAcceptPublishedNewKindsWithoutBenchmarks(string slot, HardwareKind kind)
    {
        await using var db = await Db(); var h = H(1, kind); db.Add(h); db.Add(H(2, kind, false)); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var catalog = new HardwareCatalog(db, cache, NullLogger<HardwareCatalog>.Instance, new(false), expansion: new(true));
        var state = State(slot, 1); var query = PcBuildSlots.ShareQuery(state); Assert.Contains(slot + "=1", query);
        var result = await new PcBuildService(catalog, new VerifiedCompatibilityService()).ValidateAsync(state, default);
        Assert.Single(result.Items); Assert.Empty(result.Issues); Assert.Equal(CompatibilityStatus.Unknown, result.Assessment.Status);
        var page = await catalog.SearchPageAsync(kind, new(), default); Assert.Null(Assert.Single(page.Items).Benchmark);
        Assert.NotNull(await catalog.FindAsync(kind, h.Slug, default)); Assert.Null(await catalog.FindAsync(kind, "model-2", default));
        Assert.Empty((await new PcBuildService(catalog, new VerifiedCompatibilityService()).ValidateAsync(State(slot, 2), default)).Items);
        Assert.Empty(db.ChangeTracker.Entries());
    }
    private static PcBuildState State(string slot, int id) => slot switch
    { "motherboard" => new() { Motherboard = id }, "psu" => new() { Psu = id }, "case" => new() { Case = id }, _ => new() { Cooler = id } };
    [Theory]
    [InlineData("motherboard")][InlineData("psu")][InlineData("case")][InlineData("cooler")]
    public async Task BuilderRejectsWrongKindAndAcceptsEmptyNewCategoryApiAndSharing(string slot)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        var search = await client.GetAsync("/en/pc-builder/search?kind=" + slot); Assert.Equal(HttpStatusCode.OK, search.StatusCode);
        using var payload = JsonDocument.Parse(await search.Content.ReadAsStringAsync()); Assert.Equal(0, payload.RootElement.GetProperty("items").GetArrayLength());
        await using var scope = fixture.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>();
        var cpu = await db.Hardware.FirstAsync(h => h.Kind == HardwareKind.Cpu);
        Assert.Single((await scope.ServiceProvider.GetRequiredService<IPcBuildService>().ValidateAsync(State(slot, cpu.Id), default)).Issues);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/en/pc-builder?" + PcBuildSlots.ShareQuery(State(slot, cpu.Id)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/en/pc-builder?{slot}=1&{slot}=2")).StatusCode);
    }
    [Theory]
    [InlineData(HardwareKind.Motherboard)][InlineData(HardwareKind.PowerSupply)][InlineData(HardwareKind.Case)][InlineData(HardwareKind.CpuCooler)]
    public async Task ProductionHidesDevelopmentReferencesForNewKinds(HardwareKind kind)
    {
        await using var db = await Db(); var h = H(1, kind); db.Add(h);
        db.Add(new HardwareExternalReference { Hardware = h, Source = new() { Name = HardwareContent.DevelopmentOnlySource, ReferenceUrl = "https://source.invalid" },
            IdentityKey = new('A', 64), ProviderProductId = "1", NormalizedBrand = "BRAND", NormalizedModel = "MODEL", SourceUrl = "https://source.invalid/1", LastFingerprint = new('B', 64) });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear(); using var cache = new MemoryCache(new MemoryCacheOptions());
        var catalog = new HardwareCatalog(db, cache, NullLogger<HardwareCatalog>.Instance, new(false));
        Assert.Empty(await catalog.ResolveBuilderAsync([1], default)); Assert.Empty((await catalog.SearchPageAsync(kind, new(), default)).Items);
        Assert.Null(await catalog.FindAsync(kind, h.Slug, default));
    }
    [Fact]
    public async Task ProductionHidesNewProductsWhenSourceReusePermissionIsRevoked()
    {
        await using var db = await Db(); var h = H(1, HardwareKind.Motherboard); db.Add(h);
        var source = Permission(Dataset(), false); db.Add(source); await db.SaveChangesAsync();
        db.Add(new HardwareSpecificationProductReference { HardwareId = 1, SourceId = source.Id, ProductId = "mb",
            NormalizedBrand = "BRAND", NormalizedModel = "MODEL" }); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var catalog = new HardwareCatalog(db, cache, NullLogger<HardwareCatalog>.Instance, new(false), expansion: new(true));
        Assert.Empty(await catalog.ResolveBuilderAsync([1], default)); Assert.Empty((await catalog.SearchPageAsync(HardwareKind.Motherboard, new(), default)).Items);
        Assert.Null(await catalog.FindAsync(HardwareKind.Motherboard, h.Slug, default));
    }
    [Fact]
    public async Task TransactionRollsBackEarlierProductsWhenLaterIdentityReviewIsMissing()
    {
        await using var db = await Db(); var p = Product() with { Fields = [Claim("Socket", "AM5", true)] };
        var later = p with { Id = "board-2", Model = "Different board" };
        var data = Dataset(p, later) with { ImportAllowed = true }; db.Add(Permission(data)); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new HardwareExpansionImportService(db).ImportApprovedAsync(data, true,
            [new(p.Id, "msi-b650-wifi", "identity-review-8")]));
        db.ChangeTracker.Clear(); Assert.Empty(await db.Hardware.ToListAsync()); Assert.Empty(await db.HardwareSpecificationEvidence.ToListAsync());
    }
    private static BuildSelection Selection() => new(H(1, HardwareKind.Cpu), H(2, HardwareKind.Gpu), H(3, HardwareKind.Ram), H(4, HardwareKind.Ssd), H(5, HardwareKind.Motherboard))
    { PowerSupply = H(6, HardwareKind.PowerSupply), Case = H(7, HardwareKind.Case), CpuCooler = H(8, HardwareKind.CpuCooler) };
    private static CompatibilityFacts Facts() => new()
    {
        Cpu = new(1, V("AM5"), V(150)), Gpu = new(2, V(250), V(300)), Board = new(5, V("AM5"), V(new[] { 1 }), V("DDR5"), V(4), V(128), V("mATX"), V(new[] { "SATA", "NVMe" }), V(4), V(2)),
        Ram = new Dictionary<int, RamCompatibilityFacts> { [3] = new(3, V("DDR5"), V(2), V(32)) },
        Storage = new Dictionary<int, StorageCompatibilityFacts> { [4] = new(4, V("NVMe")) },
        Psu = new(V(650), V(100), 6, V("ATX"), V(160)), Case = new(V(new[] { "Micro ATX" }), V(320), MaxCoolerHeightMm: V(170), HardwareId: 7,
            PsuFormFactors: V(new[] { "ATX" }), MaxPsuLengthMm: V(180)), Cooler = new(8, V(new[] { "AM5" }), V(160))
    };
    [Theory]
    [InlineData("BuildCheckSocket")][InlineData("BuildCheckBios")][InlineData("BuildCheckDdr")][InlineData("BuildCheckModules")]
    [InlineData("BuildCheckBoardCase")][InlineData("BuildCheckGpuLength")][InlineData("BuildCheckCoolerSocket")]
    [InlineData("BuildCheckCoolerCase")][InlineData("BuildCheckPower")][InlineData("BuildCheckPsuCase")][InlineData("BuildCheckStorageConnection")]
    public async Task VerifiedExpansionRulesPassAndMissingFieldsStayUnknown(string key)
    {
        var service = new VerifiedCompatibilityService(); var selection = Selection();
        var known = await service.AssessAsync(selection with { Facts = Facts() }, default);
        Assert.Equal(CompatibilityStatus.Compatible, known.Checks!.Single(c => c.Key == key).Status);
        var unknown = await service.AssessAsync(selection, default);
        Assert.Equal(CompatibilityStatus.Unknown, unknown.Checks!.Single(c => c.Key == key).Status);
        Assert.Equal(CompatibilityStatus.Unknown, known.Status); // dimensions, connectors and shared lanes are still unknown
    }
    [Theory]
    [InlineData("bios")][InlineData("cooler-socket")][InlineData("cooler-height")][InlineData("psu-length")][InlineData("psu-form")]
    [InlineData("gpu-length")][InlineData("power")][InlineData("ram-slots")]
    public async Task VerifiedConflictsProduceIncompatible(string conflict)
    {
        var f = Facts(); f = conflict switch
        {
            "bios" => f with { Board = f.Board! with { BiosSupportedCpuIds = V(new[] { 999 }) } },
            "cooler-socket" => f with { Cooler = f.Cooler! with { SupportedSockets = V(new[] { "LGA1700" }) } },
            "cooler-height" => f with { Cooler = f.Cooler! with { HeightMm = V(190) } },
            "psu-length" => f with { Psu = f.Psu! with { LengthMm = V(200) } },
            "psu-form" => f with { Psu = f.Psu! with { FormFactor = V("SFX") } },
            "gpu-length" => f with { Gpu = f.Gpu! with { LengthMm = V(350) } },
            "power" => f with { Psu = f.Psu! with { ContinuousWatts = V(300) } },
            _ => f with { Board = f.Board! with { MemorySlots = V(1) } }
        };
        Assert.Equal(CompatibilityStatus.Incompatible, (await new VerifiedCompatibilityService().AssessAsync(Selection() with { Facts = f }, default)).Status);
    }
    [Fact]
    public async Task MissingBiosEstimatedPowerAndWrongFactIdentitiesNeverPass()
    {
        var selection = Selection(); var f = Facts(); var service = new VerifiedCompatibilityService();
        f = f with { Board = f.Board! with { BiosSupportedCpuIds = null }, Psu = f.Psu! with { OtherMaximumLoadWatts = null },
            Case = f.Case! with { HardwareId = 999 }, Cooler = f.Cooler! with { HardwareId = 999 } };
        var result = await service.AssessAsync(selection with { Facts = f }, default);
        foreach (var key in new[] { "BuildCheckBios", "BuildCheckPower", "BuildCheckPsuCase", "BuildCheckCoolerSocket" })
            Assert.Equal(CompatibilityStatus.Unknown, result.Checks!.Single(c => c.Key == key).Status);
    }
    [Fact]
    public async Task FactsProviderRequiresSchemaOptInVerifiedEvidenceAndReviewedRights()
    {
        await using var db = await Db(); var selection = Selection(); db.Add(selection.Cpu!); await db.SaveChangesAsync();
        var source = Permission(Dataset()); db.Add(source); await db.SaveChangesAsync();
        db.Add(new HardwareSpecificationEvidence { HardwareId = 1, SourceId = source.Id, ProductId = "cpu-1", Field = "Socket", ValueJson = "\"AM5\"",
            SourceUrl = "https://manufacturer.invalid/spec", ObservedAt = DateTimeOffset.UtcNow.AddDays(-1), Verified = true, VerificationReference = "field-review", IdentityEvidence = "reviewed identity" });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Assert.Null((await new HardwareExpansionFactsProvider(db, new(false)).ResolveAsync(selection, default)).Cpu);
        Assert.Equal("AM5", (await new HardwareExpansionFactsProvider(db, new(true)).ResolveAsync(selection, default)).Cpu!.Socket!.Value);
        var denied = await db.SpecificationDataSources.SingleAsync(); denied.UpstreamRightsVerified = false; denied.ImportAllowed = false; await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Assert.Null((await new HardwareExpansionFactsProvider(db, new(true)).ResolveAsync(selection, default)).Cpu!.Socket);
    }
    [Fact]
    public async Task FactsProviderReusesReviewedStorageEvidenceAndRejectsConflictingClaims()
    {
        await using var db = await Db(); var selection = Selection(); db.AddRange(selection.Ram!, selection.Ssd!);
        var source = Permission(Dataset()); db.Add(source); await db.SaveChangesAsync();
        foreach (var (id, field, value) in new[] { (3, StorageField.MemoryType, "DDR5"), (3, StorageField.ModuleCount, "2"), (4, StorageField.Protocol, "NVMe") })
            db.Add(new StorageFieldObservation { HardwareId = id, SourceId = source.Id, ProductId = "product-" + id, Field = field, Value = value,
                SourceUrl = "https://manufacturer.invalid/spec", ObservedAt = DateTimeOffset.UtcNow.AddDays(-1), Verified = true,
                VerificationReference = "field-review", IdentityEvidence = "reviewed identity" });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear(); var provider = new HardwareExpansionFactsProvider(db, new(true));
        var facts = await provider.ResolveAsync(selection, default);
        Assert.Equal("DDR5", facts.Ram[3].Ddr!.Value); Assert.Equal(2, facts.Ram[3].Modules!.Value); Assert.Equal("NVMe", facts.Storage[4].Connection!.Value);
        db.Add(new HardwareSpecificationEvidence { HardwareId = 3, SourceId = source.Id, ProductId = "ram-3", Field = "MemoryType", ValueJson = "\"DDR4\"",
            SourceUrl = "https://manufacturer.invalid/spec", ObservedAt = DateTimeOffset.UtcNow.AddDays(-1), Verified = true, VerificationReference = "other-review", IdentityEvidence = "reviewed identity" });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        Assert.Null((await provider.ResolveAsync(selection, default)).Ram[3].Ddr);
    }
    [Theory]
    [InlineData("motherboard", HardwareKind.Motherboard)][InlineData("psu", HardwareKind.PowerSupply)]
    [InlineData("case", HardwareKind.Case)][InlineData("cooler", HardwareKind.CpuCooler)]
    public async Task JsonDetailEndpointsExposePublishedBackendDataAndSourceAttribution(string slot, HardwareKind kind)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create("Production");
        await using var scope = fixture.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>();
        var hardware = new Hardware { Kind = kind, Brand = new() { Name = "Test first-party brand" }, Model = "Reviewed fixture", Slug = "reviewed-stage8b-" + slot, IsPublished = true };
        var dataset = Dataset(); var source = Permission(dataset); db.AddRange(hardware, source); await db.SaveChangesAsync();
        db.Add(new HardwareSpecificationProductReference { HardwareId = hardware.Id, SourceId = source.Id, ProductId = "fixture-" + slot, NormalizedBrand = "TEST BRAND", NormalizedModel = "REVIEWED FIXTURE" });
        var field = kind switch { HardwareKind.Motherboard => "Socket", HardwareKind.PowerSupply => "FormFactor", HardwareKind.Case => "MaxGpuLengthMm", _ => "HeightMm" };
        db.Add(new HardwareSpecificationEvidence { HardwareId = hardware.Id, SourceId = source.Id, ProductId = "fixture-" + slot, Field = field,
            ValueJson = kind is HardwareKind.Motherboard or HardwareKind.PowerSupply ? "\"verified fixture value\"" : "160", SourceUrl = "https://manufacturer.invalid/spec",
            ObservedAt = DateTimeOffset.UtcNow.AddDays(-1), Verified = true, VerificationReference = "field-review", IdentityEvidence = "reviewed identity" });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        foreach (var path in new[] { $"/en/hardware/{slot}/{hardware.Slug}", $"/en/api/hardware-expansion/{slot}/{hardware.Slug}" })
        {
            var response = await client.GetAsync(path); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(hardware.Id, body.RootElement.GetProperty("id").GetInt32());
            Assert.Equal(dataset.LicenseUrl, body.RootElement.GetProperty("evidence")[0].GetProperty("licenseUrl").GetString());
            Assert.DoesNotContain("benchmark", body.RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }
        var allowed = await client.GetAsync($"/en/api/hardware-expansion/{slot}"); Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        var deniedSource = await db.SpecificationDataSources.SingleAsync(s => s.Id == source.Id); deniedSource.ImportAllowed = false;
        deniedSource.UpstreamRightsVerified = false; await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/en/hardware/{slot}/{hardware.Slug}")).StatusCode);
        using var revokedCatalog = JsonDocument.Parse(await client.GetStringAsync($"/en/api/hardware-expansion/{slot}"));
        Assert.Equal(0, revokedCatalog.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/en/api/hardware-expansion/cpu")).StatusCode);
    }
    [Fact]
    public async Task ApprovedFirstPartySnapshotRevisionSupportsNonGitSourceWithoutBypassingPermissions()
    {
        await using var db = await Db(); var p = Product() with { Fields = [Claim("Socket", "AM5", true)] };
        var data = Dataset(p) with { Revision = "manufacturer-web-snapshot-20261011-reviewed", ImportAllowed = true };
        db.Add(Permission(data)); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var result = await new HardwareExpansionImportService(db).ImportApprovedAsync(data, true, [new(p.Id, "reviewed-web-snapshot-fixture", "identity-review")]);
        Assert.Equal(1, result.CreatedHardware); Assert.Equal(1, result.InsertedEvidence);
        Assert.False((await db.Hardware.SingleAsync()).IsPublished);
    }
}
