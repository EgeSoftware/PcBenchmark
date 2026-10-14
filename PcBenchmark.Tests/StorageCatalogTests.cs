using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Web.Services;

namespace PcBenchmark.Tests;

public sealed class StorageCatalogTests
{
    public static IEnumerable<object[]> LocalizedKinds() => from kind in new[] { "ram", "ssd", "hdd", "usb" }
        from culture in new[] { "tr", "en" } select new object[] { kind, culture };

    [Theory]
    [MemberData(nameof(LocalizedKinds))]
    public async Task CatalogDetailAndComparisonRenderLocalizedSafeSourceData(string kind, string culture)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/{culture}/hardware/{kind}?pageSize=3"));
        Assert.Contains(culture == "tr" ? "Marka" : "Brand", html); Assert.Contains("page=2", html);
        Assert.Contains("data-compare-add", html); Assert.Contains($"/{culture}/hardware/{kind}/{kind}-00", html);
        Assert.Contains("name=\"brandId\"", html); Assert.Contains("name=\"sort\"", html);
        var detail = WebUtility.HtmlDecode(await client.GetStringAsync($"/{culture}/hardware/{kind}/{kind}-00"));
        Assert.Contains("UserBenchmark", detail); Assert.Contains("https://example.invalid/source", detail);
        Assert.Contains($"TEST-{Enum.Parse<HardwareKind>(kind, true)}-0", detail); Assert.Contains("noindex,follow", detail);
        Assert.Contains($"https://example.invalid/{culture}/hardware/{kind}/{kind}-00", detail);
        Assert.Contains(culture == "tr" ? "Kapasite" : "Capacity", detail);
        Assert.Contains(culture == "tr" ? "Veri yok" : "Not available", detail);
        var compare = WebUtility.HtmlDecode(await client.GetStringAsync($"/{culture}/compare/{kind}/{kind}-00/{kind}-01"));
        Assert.Contains("comparison-measurements", compare); Assert.Contains("table-responsive", compare);
        Assert.Contains("100", compare); Assert.Contains("101", compare); Assert.Contains("noindex,follow", compare);
        Assert.DoesNotContain("+1.0%", compare); Assert.DoesNotContain("Performance difference</th>", compare);
        var search = await client.GetStringAsync($"/{culture}/hardware/{kind}/search?q=ALPHA");
        using var payload = JsonDocument.Parse(search); Assert.Equal(4, payload.RootElement.GetArrayLength());
        Assert.All(payload.RootElement.EnumerateArray(), item => Assert.Equal(kind, item.GetProperty("kind").GetString()));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/{culture}/hardware/{kind}/selection?slugs={kind}-00&slugs={kind}-01")).StatusCode);
        var empty = WebUtility.HtmlDecode(await client.GetStringAsync($"/{culture}/hardware/{kind}?q=absent-item"));
        Assert.Contains(culture == "tr" ? "Aramanızla eşleşen" : "No hardware matches", empty);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/{culture}/hardware/{kind}/hidden-{kind}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/{culture}/compare/{kind}/{kind}-00/cpu-00")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/{culture}/compare/{kind}/{kind}-00/{kind}-00")).StatusCode);
    }

    public static IEnumerable<object[]> SortCases() => from kind in new[] { HardwareKind.Ram, HardwareKind.Ssd, HardwareKind.Hdd, HardwareKind.Usb }
        from sort in new[] { "az", "za", "score-desc", "score-asc", "samples", "rank" } select new object[] { kind, sort };

    [Theory]
    [MemberData(nameof(SortCases))]
    public async Task SearchesBrandFiltersAndSqlPaginationKeepStableSortOrder(HardwareKind kind, string sort)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        await using var scope = fixture.Services.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<IHardwareCatalog>();
        var first = await catalog.SearchPageAsync(kind, new(PageSize: 3, Sort: sort), default);
        Assert.Equal(8, first.TotalCount); Assert.Equal(3, first.TotalPages);
        var ids = new List<int>();
        for (var page = 1; page <= first.TotalPages; page++)
            ids.AddRange((await catalog.SearchPageAsync(kind, new(Page: page, PageSize: 3, Sort: sort), default)).Items.Select(h => h.Id));
        var whole = await catalog.SearchPageAsync(kind, new(PageSize: 100, Sort: sort), default);
        Assert.Equal(whole.Items.Select(h => h.Id), ids); Assert.Equal(8, ids.Distinct().Count());
        var values = whole.Items.Select(h => h.Benchmark!.Value).ToArray();
        if (sort == "score-desc") Assert.Equal(values.OrderDescending(), values);
        if (sort == "score-asc") Assert.Equal(values.Order(), values);
        if (sort == "rank") Assert.Equal(Enumerable.Range(1, 8), whole.Items.Select(h => h.Benchmark!.Rank!.Value));
        var alpha = Assert.Single(first.Brands!, b => b.Name == "Alpha");
        Assert.Equal(4, (await catalog.SearchPageAsync(
    kind,
    new("ALPHA", BrandIds: [alpha.Id]),
    default)).TotalCount);
        Assert.Equal(0, (await catalog.SearchPageAsync(kind, new("' OR 1=1--"), default)).TotalCount);
        Assert.Empty(scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>().ChangeTracker.Entries());
    }

    [Theory]
    [InlineData("ram")]
    [InlineData("ssd")]
    [InlineData("hdd")]
    [InlineData("usb")]
    public async Task ProductionHidesSourcesOnEveryRouteAndSitemap(string kind)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create("Production");
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        foreach (var culture in new[] { "tr", "en" })
        {
            var html = await client.GetStringAsync($"/{culture}/hardware/{kind}");
            Assert.DoesNotContain("UserBenchmark", html); Assert.DoesNotContain("TEST-", html);
            Assert.DoesNotContain("Processor 00", html); Assert.DoesNotContain(">Alpha (", html);
            foreach (var route in new[] { $"hardware/{kind}/{kind}-00", $"compare/{kind}/{kind}-00/{kind}-01", $"hardware/{kind}/selection?slugs={kind}-00" })
                Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/{culture}/{route}")).StatusCode);
            Assert.Equal("[]", await client.GetStringAsync($"/{culture}/hardware/{kind}/search?q=ALPHA"));
        }
        Assert.DoesNotContain($"/{kind}/{kind}-00", await client.GetStringAsync("/sitemap.xml"));
    }

    [Fact]
    public void UnknownSpecificationsAreNeverParsedFromModelNames()
    {
        foreach (var kind in new[] { HardwareKind.Ram, HardwareKind.Ssd, HardwareKind.Hdd, HardwareKind.Usb })
        {
            var h = new Hardware { Model = "Synthetic DDR5 6000 32GB 7200RPM 7000MB/s", Slug = "fixture", Kind = kind };
            Assert.All(SpecificationRows.For(h, kind), row => Assert.Null(row.Value));
        }
    }

    [Fact]
    public async Task StorageMetadataAndSearchInputsRemainHtmlEncoded()
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>();
            db.Hardware.Add(new() { Kind = HardwareKind.Usb, BrandId = 1, Model = "<script>alert('fixture')</script>",
                Slug = "escaped-usb", IsPublished = true });
            await db.SaveChangesAsync();
        }
        using var client = fixture.CreateClient();
        var detail = await client.GetStringAsync("/en/hardware/usb/escaped-usb");
        Assert.DoesNotContain("<script>alert('fixture')</script>", detail); Assert.Contains("&lt;script&gt;", detail);
        var html = await client.GetStringAsync("/en/hardware/usb?q=" + Uri.EscapeDataString("<img src=x onerror=alert(1)>"));
        Assert.DoesNotContain("<img src=x", html); Assert.Contains("&lt;img", html);
    }
}
