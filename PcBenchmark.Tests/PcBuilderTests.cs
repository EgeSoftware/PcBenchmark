using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;

namespace PcBenchmark.Tests;

public sealed class PcBuilderTests
{
    [Theory]
    [InlineData("tr", "Sistem özeti")]
    [InlineData("en", "Build summary")]
    public async Task LocalizedBuilderIsBoundedResponsiveAndNoindex(string culture, string text)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/{culture}/pc-builder"));
        Assert.Contains(text, html); Assert.Contains("noindex,follow", html);
        Assert.Contains($"https://example.invalid/{culture}/pc-builder", html);
        Assert.Contains("modal-fullscreen-sm-down", html); Assert.Contains("col-lg-8", html);
        Assert.Contains("builder-state.js", html); Assert.Contains("builder.js", html);
        Assert.Contains("aria-live=", html); Assert.DoesNotContain("<select", html);
        Assert.DoesNotContain("Processor 24", html); // no bulk preload
        Assert.Equal(9, Regex.Matches(html, "class=\"panel mb-3 build-component\"").Count);
    }

    [Theory]
    [InlineData("cpu")][InlineData("gpu")][InlineData("ram")][InlineData("ssd")][InlineData("hdd")]
    public async Task SearchesAndResolvesEachSupportedKindWithNoTracking(string kind)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        using var payload = JsonDocument.Parse(await client.GetStringAsync($"/en/pc-builder/search?kind={kind}&q=Alpha"));
        var items = payload.RootElement.GetProperty("items");
        Assert.InRange(items.GetArrayLength(), 1, 15);
        Assert.All(items.EnumerateArray(), i => Assert.Equal(kind, i.GetProperty("kind").GetString()));
        await using var scope = fixture.Services.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<IHardwareCatalog>();
        var h = (await catalog.SearchPageAsync(Enum.Parse<HardwareKind>(kind, true), new(PageSize: 1), default)).Items[0];
        var state = kind switch { "cpu" => new PcBuildState { Cpu = h.Id }, "gpu" => new() { Gpu = h.Id },
            "ram" => new() { Ram = [h.Id] }, "ssd" => new() { Ssd = [h.Id] }, _ => new() { Hdd = [h.Id] } };
        var result = await scope.ServiceProvider.GetRequiredService<IPcBuildService>().ValidateAsync(state, default);
        Assert.Equal(h.Id, Assert.Single(result.Items).Id); Assert.Empty(result.Issues);
        Assert.Equal(CompatibilityStatus.Unknown, result.Assessment.Status);
        Assert.Empty(scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>().ChangeTracker.Entries());
    }

    [Theory]
    [InlineData("usb")][InlineData("0")][InlineData("Cpu")]
    public async Task SearchRejectsUnsupportedOrNumericKinds(string kind)
    {
        using var fixture = new WebFixture(); using var client = fixture.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/en/pc-builder/search?kind={kind}")).StatusCode);
    }

    [Theory]
    [InlineData("cpu=-1")][InlineData("cpu=abc")][InlineData("cpu=1&cpu=2")]
    [InlineData("ram=1&ram=2&ram=3&ram=4&ram=5")][InlineData("v=2")]
    [InlineData("returnUrl=https://evil.invalid")][InlineData("add=1&slot=usb")][InlineData("cpu=2147483648")]
    public async Task InvalidShareParametersAreRejected(string query)
    {
        using var fixture = new WebFixture(); using var client = fixture.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/en/pc-builder?" + query)).StatusCode);
    }

    [Fact]
    public async Task MultipleDisksWrongKindHiddenMissingAndUnsupportedSlotsAreValidatedWithoutWrites()
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>();
        var before = await db.Hardware.AsNoTracking().OrderBy(h => h.Id).Select(h => new { h.Id, h.IsPublished, h.UpdatedAt }).ToArrayAsync();
        var benchmarks = await db.BenchmarkResults.CountAsync();
        var cpu = await db.Hardware.SingleAsync(h => h.Slug == "cpu-00");
        var hidden = await db.Hardware.SingleAsync(h => h.Slug == "hidden-processor");
        var ram = await db.Hardware.SingleAsync(h => h.Slug == "ram-00");
        var ssd = await db.Hardware.SingleAsync(h => h.Slug == "ssd-00");
        var hdd = await db.Hardware.SingleAsync(h => h.Slug == "hdd-00");
        db.ChangeTracker.Clear();
        var service = scope.ServiceProvider.GetRequiredService<IPcBuildService>();
        var result = await service.ValidateAsync(new() { Cpu = cpu.Id, Gpu = cpu.Id,
            Ram = [ram.Id, ram.Id], Ssd = [ssd.Id, ssd.Id], Hdd = [hdd.Id], Motherboard = cpu.Id, Psu = 999 }, default);
        Assert.Equal(6, result.Items.Count); Assert.Equal(3, result.Issues.Count);
        Assert.Null(result.State.Gpu); Assert.Null(result.State.Motherboard); Assert.Null(result.State.Psu);
        Assert.Equal(new[] { ssd.Id, ssd.Id }, result.State.Ssd);
        var bad = await service.ValidateAsync(new() { Cpu = hidden.Id, Gpu = int.MaxValue }, default);
        Assert.Empty(bad.Items); Assert.Equal(2, bad.Issues.Count);
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Equal(before, await db.Hardware.AsNoTracking().OrderBy(h => h.Id).Select(h => new { h.Id, h.IsPublished, h.UpdatedAt }).ToArrayAsync());
        Assert.Equal(benchmarks, await db.BenchmarkResults.CountAsync());
    }

    [Fact]
    public async Task SharedBuildAndDetailAdditionAreServerValidatedAndCanonicalExcludesQuery()
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>();
        var cpu = await db.Hardware.AsNoTracking().SingleAsync(h => h.Slug == "cpu-00");
        var ssd = await db.Hardware.AsNoTracking().SingleAsync(h => h.Slug == "ssd-00");
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        var state = new PcBuildState { Cpu = cpu.Id, Ssd = [ssd.Id, ssd.Id] };
        var query = PcBuildSlots.ShareQuery(state);
        Assert.True(query.Length < 2048);
        var html = await client.GetStringAsync("/en/pc-builder?" + query);
        Assert.Contains("\"sharedSelection\":true", html);
        Assert.Contains("\"id\":" + ssd.Id, html);
        Assert.Contains("href=\"https://example.invalid/en/pc-builder\"", html);
        var detail = await client.GetStringAsync("/en/hardware/cpu/cpu-00");
        Assert.Contains("Add to my build", detail); Assert.Contains("slot=cpu", detail); Assert.Contains("comparison", detail);
        var addition = await client.GetStringAsync($"/en/pc-builder?add={cpu.Id}&slot=cpu");
        Assert.Contains("\"addition\":true", addition);
        var bad = await client.GetStringAsync($"/en/pc-builder?add={ssd.Id}&slot=cpu");
        Assert.Contains("BuildInvalidItem", bad); Assert.Contains("\"items\":[]", bad);
    }

    [Fact]
    public async Task JsonRestorationRequiresAntiforgeryAndRejectsBadShapes()
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/en/pc-builder/validate", new PcBuildState())).StatusCode);
        var html = await client.GetStringAsync("/en/pc-builder");
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        client.DefaultRequestHeaders.Add("RequestVerificationToken", token);
        foreach (var state in new[] { new PcBuildState { Version = 2 }, new() { Cpu = -1 }, new() { Ram = null! },
            new() { Ssd = Enumerable.Repeat(1, 9).ToArray() } })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/en/pc-builder/validate", state)).StatusCode);
        var response = await client.PostAsJsonAsync("/en/pc-builder/validate", new PcBuildState { Cpu = int.MaxValue });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<PcBuildResult>())!;
        Assert.Null(result.State.Cpu); Assert.Single(result.Issues);
    }

    [Fact]
    public async Task ProductionCannotRestoreSearchOrShareDevelopmentOnlyHardware()
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create("Production");
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>();
        var privateCpu = await db.Hardware.AsNoTracking().SingleAsync(h => h.Slug == "cpu-00");
        var publicCpu = await db.Hardware.AsNoTracking().SingleAsync(h => h.Slug == "reviewed-processor");
        var result = await scope.ServiceProvider.GetRequiredService<IPcBuildService>().ValidateAsync(new() { Cpu = privateCpu.Id }, default);
        Assert.Empty(result.Items);
        Assert.Single((await scope.ServiceProvider.GetRequiredService<IPcBuildService>().ValidateAsync(new() { Cpu = publicCpu.Id }, default)).Items);
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        Assert.Contains("\"items\":[]", await client.GetStringAsync("/en/pc-builder/search?kind=ssd"));
        Assert.Contains("\"items\":[]", await client.GetStringAsync($"/en/pc-builder?cpu={privateCpu.Id}"));
    }

    private static VerifiedValue<T> V<T>(T value) => new(value, "https://manufacturer.invalid/spec", "review-1", DateTimeOffset.UtcNow.AddDays(-1));
    private static Hardware H(int id, HardwareKind kind) => new() { Id = id, Kind = kind, Slug = "fixture", Model = "Fixture", IsPublished = true };
    private static BuildSelection Complete()
    {
        var cpu = H(1, HardwareKind.Cpu); var gpu = H(2, HardwareKind.Gpu); var ram = H(3, HardwareKind.Ram);
        var ssd = H(4, HardwareKind.Ssd); var board = H(5, HardwareKind.Motherboard);
        return new(cpu, gpu, ram, ssd, board) { Facts = new()
        {
            Cpu = new(1, V("AM5"), V(150)), Gpu = new(2, V(250), V(280), V(120), V(2)),
            Ram = new Dictionary<int, RamCompatibilityFacts> { [3] = new(3, V("DDR5"), V(2), V(32)) },
            Storage = new Dictionary<int, StorageCompatibilityFacts> { [4] = new(4, V("NVMe")) },
            Board = new(5, V("AM5"), V(new[] { 1 }), V("DDR5"), V(4), V(128), V("ATX"), V(new[] { "SATA", "NVMe" }), V(4), V(2)),
            Psu = new(V(650), V(100)), Case = new(V(new[] { "ATX" }), V(320), V(150), V(3), V(170)), CoolerHeightMm = V(160)
        } };
    }
    [Fact]
    public async Task MissingOrUnverifiedSpecsNeverClaimCompatibility()
    {
        var service = new VerifiedCompatibilityService();
        Assert.Equal(CompatibilityStatus.NotEvaluated, (await service.AssessAsync(new(null, null, null, null, null), default)).Status);
        var selection = Complete();
        var empty = await service.AssessAsync(selection with { Facts = new() }, default);
        Assert.Equal(CompatibilityStatus.Unknown, empty.Status);
        Assert.DoesNotContain(empty.Checks!, c => c.Status == CompatibilityStatus.Compatible);
        var bad = V("AM5") with { VerificationReference = "" };
        var result = await service.AssessAsync(selection with { Facts = selection.Facts with { Cpu = new(1, bad, V(150)) } }, default);
        Assert.Equal(CompatibilityStatus.Unknown, result.Checks!.Single(c => c.Key == "BuildCheckSocket").Status);
        var wrongIdentity = await service.AssessAsync(selection with { Facts = selection.Facts with { Cpu = new(999, V("AM5"), V(150)) } }, default);
        Assert.Equal(CompatibilityStatus.Unknown, wrongIdentity.Checks!.Single(c => c.Key == "BuildCheckSocket").Status);
    }
    [Fact]
    public async Task VerifiedChecksPassButDoNotCertifyWholeSystem()
    {
        var result = await new VerifiedCompatibilityService().AssessAsync(Complete(), default);
        Assert.All(result.Checks!.Where(c => c.Key is not ("BuildCheckCoolerSocket" or "BuildCheckPsuCase")), c => Assert.Equal(CompatibilityStatus.Compatible, c.Status));
        Assert.All(result.Checks!.Where(c => c.Key is "BuildCheckCoolerSocket" or "BuildCheckPsuCase"), c => Assert.Equal(CompatibilityStatus.NotEvaluated, c.Status));
        Assert.Equal(CompatibilityStatus.Unknown, result.Status);
    }
    [Theory]
    [InlineData("BuildCheckSocket")][InlineData("BuildCheckBios")][InlineData("BuildCheckDdr")]
    [InlineData("BuildCheckModules")][InlineData("BuildCheckCapacity")][InlineData("BuildCheckPower")]
    [InlineData("BuildCheckBoardCase")][InlineData("BuildCheckGpuCase")][InlineData("BuildCheckCoolerCase")]
    [InlineData("BuildCheckStorageConnection")][InlineData("BuildCheckStoragePorts")]
    public async Task VerifiedConflictsAreIncompatible(string key)
    {
        var selection = Complete(); var f = selection.Facts;
        f = key switch
        {
            "BuildCheckSocket" => f with { Cpu = f.Cpu! with { Socket = V("LGA1700") } },
            "BuildCheckBios" => f with { Board = f.Board! with { BiosSupportedCpuIds = V(new[] { 9 }) } },
            "BuildCheckDdr" => f with { Board = f.Board! with { Ddr = V("DDR4") } },
            "BuildCheckModules" => f with { Board = f.Board! with { MemorySlots = V(1) } },
            "BuildCheckCapacity" => f with { Board = f.Board! with { MaxMemoryGb = V(16) } },
            "BuildCheckPower" => f with { Psu = new(V(400), V(100)) },
            "BuildCheckBoardCase" => f with { Case = f.Case! with { BoardFormFactors = V(new[] { "ITX" }) } },
            "BuildCheckGpuCase" => f with { Case = f.Case! with { MaxGpuLengthMm = V(250) } },
            "BuildCheckCoolerCase" => f with { Case = f.Case! with { MaxCoolerHeightMm = V(150) } },
            "BuildCheckStorageConnection" => f with { Board = f.Board! with { StorageConnections = V(new[] { "SATA" }) } },
            _ => f with { Board = f.Board! with { NvmeSlots = V(0) } }
        };
        var result = await new VerifiedCompatibilityService().AssessAsync(selection with { Facts = f }, default);
        Assert.Equal(CompatibilityStatus.Incompatible, result.Status);
        Assert.Equal(CompatibilityStatus.Incompatible, result.Checks!.Single(c => c.Key == key).Status);
    }
    [Fact]
    public async Task DuplicateRamKitsAndDisksCountTowardPhysicalLimits()
    {
        var s = Complete();
        var result = await new VerifiedCompatibilityService().AssessAsync(s with { Rams = [s.Ram!, s.Ram!, s.Ram!], Ssds = [s.Ssd!, s.Ssd!, s.Ssd!] }, default);
        Assert.Equal(CompatibilityStatus.Incompatible, result.Checks!.Single(c => c.Key == "BuildCheckModules").Status);
        Assert.Equal(CompatibilityStatus.Incompatible, result.Checks!.Single(c => c.Key == "BuildCheckStoragePorts").Status);
        await Assert.ThrowsAsync<OperationCanceledException>(() => new VerifiedCompatibilityService().AssessAsync(s, new(true)));
    }
}
