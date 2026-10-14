using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Services;

namespace PcBenchmark.Tests;

public sealed class CatalogTests
{
    [Theory]
    [InlineData(HardwareKind.Cpu, 51)]
    [InlineData(HardwareKind.Gpu, 8)]
    public async Task CatalogCountsPublishedProductsAndPagesWithoutOverlap(HardwareKind kind, int expected)
    {
        await using var fixture = await CatalogFixture.Create();
        await using var scope = fixture.Services.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<IHardwareCatalog>();
        var all = new List<HardwareOption>();
        var first = await catalog.SearchPageAsync(kind, new(PageSize: 10), default);
        Assert.Equal(expected, first.TotalCount); Assert.True(first.Items.Count <= 10);
        for (var page = 1; page <= first.TotalPages; page++)
            all.AddRange((await catalog.SearchPageAsync(kind, new(Page: page, PageSize: 10), default)).Items);
        Assert.Equal(expected, all.Count); Assert.Equal(expected, all.Select(h => h.Id).Distinct().Count());
        var reverse = new List<HardwareOption>();
        for (var page = 1; page <= first.TotalPages; page++)
            reverse.AddRange((await catalog.SearchPageAsync(kind, new(Page: page, PageSize: 10, Sort: "za"), default)).Items);
        Assert.Equal(all.Select(h => h.Id).Reverse(), reverse.Select(h => h.Id));
        var db = scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>();
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task SearchBrandFilteringEmptyResultAndPageBoundsUseSameVisibleDataset()
    {
        await using var fixture = await CatalogFixture.Create();
        await using var scope = fixture.Services.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<IHardwareCatalog>();
        var alpha = await catalog.SearchPageAsync(HardwareKind.Cpu, new("ALPHA", PageSize: 100), default);
        Assert.Equal(26, alpha.TotalCount);
        var brand = Assert.Single(alpha.Brands!, b => b.Name == "Alpha");
        var filtered = await catalog.SearchPageAsync(
    HardwareKind.Cpu,
    new("Processor", BrandIds: [brand.Id]),
    default);
        Assert.Equal(26, filtered.TotalCount);
        Assert.DoesNotContain(filtered.Brands!, b => b.Name == "Hidden brand");
        Assert.Equal(0, (await catalog.SearchPageAsync(HardwareKind.Cpu, new("' OR 1=1--"), default)).TotalCount);
        Assert.Equal(0, (await catalog.SearchPageAsync(HardwareKind.Cpu, new(BrandIds: [99999]), default)).TotalCount);
        var beyond = await catalog.SearchPageAsync(HardwareKind.Cpu, new(Page: int.MaxValue, PageSize: 100000), default);
        Assert.Equal(100, beyond.PageSize); Assert.Equal(1, beyond.Page); Assert.Equal(51, beyond.Items.Count);
    }

    [Fact]
    public async Task BenchmarkCardsMatchDetailHardwareAndUnpublishedProductsRemainHidden()
    {
        await using var fixture = await CatalogFixture.Create();
        await using var scope = fixture.Services.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<IHardwareCatalog>();
        foreach (var kind in new[] { HardwareKind.Cpu, HardwareKind.Gpu })
        {
            var page = await catalog.SearchPageAsync(kind, new(), default);
            foreach (var item in page.Items)
            {
                var product = await catalog.FindAsync(kind, item.Slug, default);
                Assert.NotNull(product); var benchmark = Assert.Single(product.Benchmarks);
                Assert.Equal(product.Id, benchmark.HardwareId); Assert.Equal(benchmark.Value, item.Benchmark!.Value);
                Assert.Equal(benchmark.Source.Name, item.Benchmark.SourceName);
                Assert.Equal(benchmark.Source.ReferenceUrl, item.Benchmark.SourceUrl);
            }
        }
        Assert.Null(await catalog.FindAsync(HardwareKind.Cpu, "hidden-processor", default));
        Assert.Null(await catalog.FindAsync(HardwareKind.Gpu, "cpu-00", default));
    }

    [Theory]
    [InlineData("tr", "Marka", "Sayfa 1 / 6", "Kaynak puanı")]
    [InlineData("en", "Brand", "Page 1 of 6", "Source score")]
    public async Task LocalizedCatalogAndCpuGpuDetailsRenderSourcedData(string culture, string brandText, string pageText, string scoreText)
    {
        await using var fixture = await CatalogFixture.Create();
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        var catalog = WebUtility.HtmlDecode(await client.GetStringAsync($"/{culture}/hardware/cpu?pageSize=10"));
        Assert.Contains(brandText, catalog); Assert.Contains(pageText, catalog); Assert.Contains(scoreText, catalog);
        Assert.Contains("UserBenchmark", catalog); Assert.Contains("page=2", catalog);
        Assert.Contains("name=\"brandId\"", catalog); Assert.Contains("name=\"sort\"", catalog);
        foreach (var route in new[] { "cpu/cpu-00", "gpu/gpu-00" })
        {
            var detail = WebUtility.HtmlDecode(await client.GetStringAsync($"/{culture}/hardware/{route}"));
            Assert.Contains("UserBenchmark", detail); Assert.Contains("https://example.invalid/source", detail);
            Assert.Contains("noindex,follow", detail);
        }
        var empty = WebUtility.HtmlDecode(await client.GetStringAsync($"/{culture}/hardware/cpu?q=no-such-item"));
        Assert.Contains(culture == "tr" ? "Aramanızla eşleşen" : "No hardware matches", empty);
    }

    [Theory]
    [InlineData("page=-1")]
    [InlineData("page=oops")]
    [InlineData("pageSize=100000")]
    [InlineData("brandId=-1")]
    [InlineData("sort=drop-table")]
    public async Task InvalidFiltersAreRejected(string query)
    {
        await using var fixture = await CatalogFixture.Create();
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/en/hardware/cpu?" + query)).StatusCode);
    }

    [Fact]
    public async Task ProductionHidesUserBenchmarkAcrossCatalogDetailsComparisonSitemapAndBrandOptions()
    {
        await using var fixture = await CatalogFixture.Create("Production");
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        var list = WebUtility.HtmlDecode(await client.GetStringAsync("/en/hardware/cpu"));
        Assert.Contains("Reviewed Processor", list); Assert.DoesNotContain("UserBenchmark", list); Assert.DoesNotContain("Beta", list);
        foreach (var route in new[] { "/en/hardware/cpu/cpu-00", "/en/hardware/gpu/gpu-00", "/en/compare/cpu/cpu-00/cpu-01" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(route)).StatusCode);
        var sitemap = await client.GetStringAsync("/sitemap.xml");
        Assert.DoesNotContain("cpu-00", sitemap); Assert.DoesNotContain("gpu-00", sitemap); Assert.Contains("reviewed-processor", sitemap);
        var detail = await client.GetStringAsync("/en/hardware/cpu/reviewed-processor");
        Assert.Contains("index,follow", detail);
    }

    [Fact]
    public async Task DevelopmentSourceNeverEntersSitemapAndCacheCannotCrossEnvironmentPolicy()
    {
        await using var fixture = await CatalogFixture.Create();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>();
        using var sharedCache = new MemoryCache(new MemoryCacheOptions());
        var development = new HardwareCatalog(db, sharedCache, NullLogger<HardwareCatalog>.Instance, new(true));
        var production = new HardwareCatalog(db, sharedCache, NullLogger<HardwareCatalog>.Instance);
        Assert.Equal(51, (await development.SearchAsync(HardwareKind.Cpu, null, default)).TotalCount);
        Assert.Equal(1, (await production.SearchAsync(HardwareKind.Cpu, null, default)).TotalCount);
        Assert.Single(await development.IndexableAsync(default));
    }

    internal sealed class CatalogFixture(string environment) : WebApplicationFactory<Program>, IAsyncDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        public static async Task<CatalogFixture> Create(string environment = "Development")
        {
            var factory = new CatalogFixture(environment); await factory.connection.OpenAsync();
            await using var db = new PcBenchmarkDbContext(new DbContextOptionsBuilder<PcBenchmarkDbContext>().UseSqlite(factory.connection).Options);
            await db.Database.EnsureCreatedAsync();
            var alpha = new Brand { Name = "Alpha" }; var beta = new Brand { Name = "Beta" };
            var source = new BenchmarkSource { Name = "UserBenchmark", ReferenceUrl = "https://example.invalid/source" };
            foreach (var kind in new[] { HardwareKind.Cpu, HardwareKind.Gpu, HardwareKind.Ram, HardwareKind.Ssd, HardwareKind.Hdd, HardwareKind.Usb })
            {
                var metric = new BenchmarkMetric { Key = $"fixture-{kind}", Name = "Test metric", HardwareKind = kind,
                    MeasurementType = "fixture", Unit = null };
                var count = kind == HardwareKind.Cpu ? 50 : 8;
                for (var i = 0; i < count; i++)
                {
                    var h = new Hardware { Brand = i < count / 2 ? alpha : beta, Model = $"Processor {i / 2:D2}",
                        Slug = $"{kind.ToString().ToLowerInvariant()}-{i:D2}", Kind = kind, IsPublished = true };
                    h.Benchmarks.Add(new() { Source = source, Metric = metric, Value = 100 + i, Rank = i + 1, SampleCount = 10,
                        Scenario = "test", MethodologyVersion = "test", IsComparable = false, MeasuredAt = null });
                    if (kind is HardwareKind.Ram or HardwareKind.Ssd or HardwareKind.Hdd or HardwareKind.Usb)
                    {
                        h.Benchmarks[0].ExternalReference = new() { Hardware = h, Source = source, IdentityKey = $"fixture-{kind}-{i}",
                            ProviderProductId = $"fixture-{kind}-{i}", NormalizedBrand = h.Brand.Name, NormalizedModel = h.Model,
                            SourceUrl = "https://example.invalid/source", LastFingerprint = "synthetic",
                            PartNumbers = [new() { Value = $"TEST-{kind}-{i}", NormalizedValue = $"TEST-{kind}-{i}" }] };
                    }
                    db.Hardware.Add(h);
                }
            }
            db.Hardware.Add(new() { Kind = HardwareKind.Cpu, Brand = new() { Name = "Hidden brand" }, Model = "Private Processor", Slug = "hidden-processor", IsPublished = false });
            foreach (var kind in new[] { HardwareKind.Ram, HardwareKind.Ssd, HardwareKind.Hdd, HardwareKind.Usb })
                db.Hardware.Add(new() { Kind = kind, Brand = alpha, Model = "Private storage fixture", Slug = $"hidden-{kind.ToString().ToLowerInvariant()}", IsPublished = false });
            var reviewed = new Hardware { Kind = HardwareKind.Cpu, Brand = alpha, Model = "Reviewed Processor", Slug = "reviewed-processor", IsPublished = true };
            reviewed.Benchmarks.Add(new() { Source = new() { Name = "Reviewed source", ReferenceUrl = "https://example.invalid/reviewed" },
                Metric = new() { Key = "reviewed-metric", Name = "Reviewed metric", HardwareKind = HardwareKind.Cpu, Unit = "points", MeasurementType = "fixture" },
                Value = 10, SampleCount = 10, MeasuredAt = DateTimeOffset.UnixEpoch, Scenario = "test", MethodologyVersion = "test" });
            db.Hardware.Add(reviewed); await db.SaveChangesAsync(); return factory;
        }
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
                { ["ConnectionStrings:PcBenchmark"] = "", ["Site:BaseUrl"] = "https://example.invalid" }));
            builder.ConfigureServices(s =>
            {
                s.RemoveAll<PcBenchmarkDbContext>(); s.RemoveAll<DbContextOptions<PcBenchmarkDbContext>>();
                s.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<PcBenchmarkDbContext>>();
                s.AddDbContext<PcBenchmarkDbContext>(o => o.UseSqlite(connection));
                s.RemoveAll<IHardwareCatalog>(); s.AddScoped<IHardwareCatalog, HardwareCatalog>();
                s.AddDataProtection().UseEphemeralDataProtectionProvider();
            });
        }
        public override async ValueTask DisposeAsync() { await base.DisposeAsync(); await connection.DisposeAsync(); }
    }
}
