using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Import;
using PcBenchmark.Infrastructure.Services;

namespace PcBenchmark.Tests;

public sealed class CpuDatasetTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 10, 0, 0, 0, TimeSpan.Zero);
    private const string Commit = "0123456789abcdef0123456789abcdef01234567";

    [Fact]
    public async Task LocalAdapterProjectsOnlyCpuAndNeverCertifiesClaimsOrMapsMixedPower()
    {
        using var input = await Input.Create();
        var snapshot = await PcBuilderCpuDatasetReader.ReadAsync(input.File, Commit, Now);
        Assert.Equal(2, snapshot.TotalHardware); Assert.Single(snapshot.Cpus); Assert.Equal(1, snapshot.CategoryCounts["gpu"]);
        var cpu = snapshot.Cpus[0];
        Assert.Equal(250m, cpu.ReportedPowerWatts); Assert.Null(cpu.UpstreamUrl); Assert.Empty(cpu.PartNumbers);
        Assert.All(cpu.Fields, field => Assert.False(field.Verified));
        Assert.DoesNotContain(cpu.Fields, f => f.Field is CpuField.BaseClockGhz or CpuField.TdpWatts or CpuField.ProcessorBasePowerWatts or CpuField.MaximumTurboPowerWatts);
        Assert.Equal(64, snapshot.Provenance.DatasetSha256.Length);
        Assert.Contains("CPU-only", snapshot.Provenance.Changes); Assert.Contains("cpu-fixture", snapshot.MissingSourceIds);
    }

    [Theory]
    [InlineData("CC BY-NC 4.0", false, false)]
    [InlineData("CC BY 4.0", true, false)]
    [InlineData("CC BY 4.0", false, true)]
    public async Task InvalidLicenseDuplicatePropertiesAndDuplicateIdsAreRejected(string license, bool duplicateProperty, bool duplicateId)
    {
        using var input = await Input.Create(license, duplicateProperty, duplicateId);
        await Assert.ThrowsAsync<InvalidDataException>(() => PcBuilderCpuDatasetReader.ReadAsync(input.File, Commit, Now));
    }

    [Fact]
    public async Task InvalidNumbersAndFutureDatesAreVisibleWithoutInventedValues()
    {
        using var input = await Input.Create();
        var json = await File.ReadAllTextAsync(input.File);
        await File.WriteAllTextAsync(input.File, json.Replace("\"cores\":8", "\"cores\":-1").Replace("2026-07-29", "2099-01-01"));
        var cpu = Assert.Single((await PcBuilderCpuDatasetReader.ReadAsync(input.File, Commit, Now)).Cpus);
        Assert.DoesNotContain(cpu.Fields, f => f.Field == CpuField.Cores); Assert.Equal(2, cpu.Issues.Count);
    }

    [Fact]
    public async Task MissingLocalDocumentsAndUnpinnedCommitAreRejected()
    {
        using var input = await Input.Create();
        await Assert.ThrowsAsync<InvalidDataException>(() => PcBuilderCpuDatasetReader.ReadAsync(input.File, "main", Now));
        System.IO.File.Delete(Path.Combine(input.Directory, "LICENSE"));
        await Assert.ThrowsAsync<InvalidDataException>(() => PcBuilderCpuDatasetReader.ReadAsync(input.File, Commit, Now));
    }

    [Theory]
    [InlineData("Fixture 1234K", "Fixture 1234K", "Intel", "Intel", false, false, CpuMatchStatus.ExactMatch)]
    [InlineData("Fixture 1234KF", "Fixture 1234K", "Intel", "Intel", false, false, CpuMatchStatus.ReviewRequired)]
    [InlineData("Fixture 1234U", "Fixture 1234U", "Intel", "Intel", false, false, CpuMatchStatus.ReviewRequired)]
    [InlineData("Fixture 1234K", "Fixture 1234K", "AMD", "Intel", false, false, CpuMatchStatus.NotFound)]
    [InlineData("Other family 1234K", "Fixture 1234K", "Intel", "Intel", false, false, CpuMatchStatus.NotFound)]
    [InlineData("Fixture 1234K", "Fixture 1234K", "Intel", "Intel", true, false, CpuMatchStatus.ReviewRequired)]
    [InlineData("Fixture 1234K", "Fixture 1234K", "Intel", "Intel", false, true, CpuMatchStatus.ReviewRequired)]
    public async Task IdentityGuardsAndReadOnlyAuditProtectCatalog(string sqlModel, string sourceModel, string sqlBrand, string sourceBrand,
        bool duplicateTarget, bool socketConflict, CpuMatchStatus expected)
    {
        using var input = await Input.Create();
        var snapshot = await PcBuilderCpuDatasetReader.ReadAsync(input.File, Commit, Now);
        snapshot = snapshot with { Cpus = [snapshot.Cpus[0] with { Brand = sourceBrand, Model = sourceModel }] };
        await using var connection = new SqliteConnection("Data Source=:memory:"); await connection.OpenAsync();
        await using (var seed = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlite(connection).Options))
        {
            await seed.Database.EnsureCreatedAsync();
            var brand = new Brand { Name = sqlBrand };
            var hardware = new Hardware { Id = 1, Model = sqlModel, Slug = "synthetic-cpu-1", Brand = brand, Kind = HardwareKind.Cpu, IsPublished = true };
            if (socketConflict) hardware.Cpu = new() { HardwareId = 1, Socket = "AM5" };
            seed.Hardware.Add(hardware);
            if (duplicateTarget) seed.Hardware.Add(new Hardware { Id = 2, Model = sqlModel, Slug = "synthetic-cpu-2", Brand = brand, Kind = HardwareKind.Cpu });
            await seed.SaveChangesAsync();
        }
        await using var db = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlite(connection)
            .AddInterceptors(new SelectOnlyCommandInterceptor()).Options);
        var report = await new CpuSpecificationAnalysis(db).RunDatasetAsync(snapshot);
        Assert.Equal(expected, report.Rows[0].Status); Assert.True(report.DatabaseUnchanged);
        Assert.Equal(0, report.SavedRows); Assert.Equal(0, report.SafelyImportableHardwareCount); Assert.False(report.ImportSupported);
        Assert.Equal(0, report.PotentialMissingFields["PowerWatts"]); Assert.Equal(0, report.PotentialMissingFields["BaseClockGhz"]);
        if (expected == CpuMatchStatus.ExactMatch)
        {
            Assert.Equal(1, report.PotentialMissingFields["Cores"]);
            Assert.All(report.Rows[0].PotentialDifferences, d => Assert.False(d.Evidence.Verified));
        }
        else Assert.Empty(report.Rows[0].PotentialDifferences);
        Assert.Equal(1, await db.Hardware.CountAsync(h => h.IsPublished));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Hardware.ExecuteUpdateAsync(u => u.SetProperty(h => h.IsPublished, false)));
    }

    private sealed class Input(string directory) : IDisposable
    {
        public string Directory => directory;
        public string File => Path.Combine(directory, "pc-builder-parts.json");
        public static async Task<Input> Create(string license = "CC BY 4.0", bool duplicateProperty = false, bool duplicateId = false)
        {
            var directory = Path.Combine(Path.GetTempPath(), "PcBenchmark-cpu-adapter-test-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(directory);
            var input = new Input(directory);
            var cpu = """{"id":"cpu-fixture","vendor":"Intel","model":"Fixture 1234K","cores":8,"threads":16,"boost_ghz":5.2,"socket":"LGA1700","tdp_w":250,"ram_type":"DDR5","last_verified":"2026-07-29"}""";
            if (duplicateProperty) cpu = cpu.Replace("\"cores\":8", "\"cores\":8,\"cores\":12");
            var meta = JsonSerializer.Serialize(new { license, license_url = PcBuilderCpuDatasetReader.LicenseUrl });
            await System.IO.File.WriteAllTextAsync(input.File, "{\"_meta\":" + meta + ",\"cpu\":[" + cpu + (duplicateId ? "," + cpu : "") + "],\"gpu\":[{}],\"motherboard\":[],\"ram\":[],\"storage\":[],\"psu\":[],\"case\":[]}");
            await System.IO.File.WriteAllTextAsync(Path.Combine(directory, "LICENSE"), "Attribution 4.0 International — synthetic test document, never legal evidence.");
            await System.IO.File.WriteAllTextAsync(Path.Combine(directory, "README.md"), "Synthetic test dataset of desktop PC components.");
            return input;
        }
        public void Dispose() => System.IO.Directory.Delete(directory, recursive: true);
    }
}
