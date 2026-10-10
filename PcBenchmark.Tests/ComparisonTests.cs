using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;

namespace PcBenchmark.Tests;

public sealed class ComparisonTests
{
    [Theory]
    [InlineData("tr", "cpu", "Kaynağa özel sıra", "Veri bulunmuyor")]
    [InlineData("en", "cpu", "Source-specific rank", "No data available")]
    [InlineData("tr", "gpu", "Kaynağa özel sıra", "Veri bulunmuyor")]
    [InlineData("en", "gpu", "Source-specific rank", "No data available")]
    public async Task PairRendersIndependentScoresAndLocalizedMissingData(string culture, string kind, string rankLabel, string missing)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        using var client = fixture.CreateClient(new() { BaseAddress = new("https://localhost") });
        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/{culture}/compare/{kind}/{kind}-00/{kind}-01"));
        Assert.Contains(rankLabel, html); Assert.Contains(missing, html); Assert.Contains("UserBenchmark", html);
        Assert.Contains("100", html); Assert.Contains("101", html); Assert.Contains("noindex,follow", html);
        Assert.Contains("comparison-measurements", html); Assert.Contains("data-hardware-picker", html);
        Assert.Contains("data-change-hardware", html); Assert.Contains("table-responsive", html);
        Assert.DoesNotContain("+1.0%", html); Assert.DoesNotContain("class=\"accent\"", html);
        Assert.DoesNotContain("<th scope=\"col\">Performance difference", html);
    }

    [Theory]
    [InlineData("cpu/cpu-00/gpu-00", HttpStatusCode.NotFound)]
    [InlineData("gpu/gpu-00/cpu-00", HttpStatusCode.NotFound)]
    [InlineData("cpu/cpu-00/cpu-00", HttpStatusCode.BadRequest)]
    [InlineData("cpu/cpu-00/hidden-processor", HttpStatusCode.NotFound)]
    [InlineData("cpu/cpu-00/INVALID", HttpStatusCode.NotFound)]
    [InlineData("cpu/cpu-00/no-such-slug", HttpStatusCode.NotFound)]
    public async Task InvalidPairsAreRejectedByServer(string route, HttpStatusCode expected)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        using var client = fixture.CreateClient();
        Assert.Equal(expected, (await client.GetAsync("/en/compare/" + route)).StatusCode);
    }

    [Theory]
    [InlineData("cpu")]
    [InlineData("gpu")]
    public async Task SearchIsBoundedAndOnlyExposesVisibleSameKind(string kind)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        using var client = fixture.CreateClient();
        var response = await client.GetAsync($"/en/hardware/{kind}/search?q=Processor");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        using var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.InRange(data.RootElement.GetArrayLength(), 1, 15);
        if (kind == "cpu") Assert.Equal(15, data.RootElement.GetArrayLength());
        Assert.All(data.RootElement.EnumerateArray(), item => { Assert.Equal(kind, item.GetProperty("kind").GetString()); Assert.DoesNotContain("hidden", item.GetProperty("slug").GetString()!); });
        Assert.Contains("cpu-00", await client.GetStringAsync("/en/hardware/cpu/search?q=alpha"));
        Assert.Equal("[]", await client.GetStringAsync($"/en/hardware/{kind}/search?q=not-a-product"));
        foreach (var q in new[] { "", "a", "  ", "\u200e\u200e", new string('x', 101) })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/en/hardware/{kind}/search?q={Uri.EscapeDataString(q)}")).StatusCode);
    }

    [Fact]
    public async Task PersistedSelectionsAreRevalidatedAndProductionHasNoBypass()
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        using var client = fixture.CreateClient();
        var response = await client.GetAsync("/en/hardware/cpu/selection?slugs=cpu-00&slugs=cpu-01");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore);
        foreach (var query in new[] { "", "slugs=cpu-00&slugs=cpu-00", "slugs=cpu-00&slugs=cpu-01&slugs=cpu-02", "slugs=INVALID" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/en/hardware/cpu/selection?" + query)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/en/hardware/cpu/selection?slugs=gpu-00")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/en/hardware/cpu/selection?slugs=hidden-processor")).StatusCode);
        await using var production = await CatalogTests.CatalogFixture.Create("Production");
        using var publicClient = production.CreateClient();
        Assert.Equal("[]", await publicClient.GetStringAsync("/en/hardware/gpu/search?q=Processor"));
        Assert.Equal(HttpStatusCode.NotFound, (await publicClient.GetAsync("/en/hardware/cpu/selection?slugs=cpu-00")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await publicClient.GetAsync("/en/compare/cpu/cpu-00/cpu-01")).StatusCode);
    }

    [Theory]
    [InlineData("az")]
    [InlineData("za")]
    [InlineData("score-desc")]
    [InlineData("score-asc")]
    [InlineData("rank")]
    [InlineData("samples")]
    public async Task EverySortIsStableWithPagingAndMissingResults(string sort)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        await using var scope = fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>();
        db.Hardware.Add(new() { Kind = HardwareKind.Cpu, BrandId = 1, Model = "Empty result", Slug = "empty-result", IsPublished = true });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var catalog = scope.ServiceProvider.GetRequiredService<IHardwareCatalog>();
        var pages = new List<HardwareOption>();
        var first = await catalog.SearchPageAsync(HardwareKind.Cpu, new(PageSize: 7, Sort: sort), default);
        for (var page = 1; page <= first.TotalPages; page++)
            pages.AddRange((await catalog.SearchPageAsync(HardwareKind.Cpu, new(Page: page, PageSize: 7, Sort: sort), default)).Items);
        Assert.Equal(52, pages.Count); Assert.Equal(52, pages.Select(h => h.Id).Distinct().Count());
        var whole = await catalog.SearchPageAsync(HardwareKind.Cpu, new(PageSize: 100, Sort: sort), default);
        Assert.Equal(whole.Items.Select(h => h.Id), pages.Select(h => h.Id));
        if (sort.StartsWith("score"))
        {
            var values = pages.Where(h => h.Benchmark != null).Select(h => h.Benchmark!.Value).ToArray();
            Assert.Equal(sort == "score-desc" ? values.OrderByDescending(v => v) : values.OrderBy(v => v), values);
            Assert.Equal("empty-result", pages.Last().Slug);
        }
        if (sort == "rank") Assert.Equal(Enumerable.Range(1, 50), pages.Where(h => h.Benchmark?.Rank != null).Select(h => h.Benchmark!.Rank!.Value));
        if (sort == "samples") Assert.Equal(pages.Select(h => h.Id).OrderBy(id => id), pages.Select(h => h.Id)); // Equal sample values use Id; empty result last.
        if (sort is "az" or "za")
        {
            var models = (await db.Hardware.AsNoTracking().Where(h => h.Kind == HardwareKind.Cpu && h.IsPublished).ToListAsync()).ToDictionary(h => h.Id);
            var expected = sort == "az" ? models.Values.OrderBy(h => h.Model).ThenBy(h => h.Id) : models.Values.OrderByDescending(h => h.Model).ThenByDescending(h => h.Id);
            Assert.Equal(expected.Select(h => h.Id), pages.Select(h => h.Id));
        }
    }

    [Theory]
    [InlineData("tr")]
    [InlineData("en")]
    public async Task ReversedPairsShareCanonicalAndDynamicSeo(string culture)
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        using var client = fixture.CreateClient();
        var a = WebUtility.HtmlDecode(await client.GetStringAsync($"/{culture}/compare/cpu/cpu-00/cpu-01"));
        var b = WebUtility.HtmlDecode(await client.GetStringAsync($"/{culture}/compare/cpu/cpu-01/cpu-00"));
        var canonical = $"<link rel=\"canonical\" href=\"https://example.invalid/{culture}/compare/cpu/cpu-00/cpu-01\"";
        Assert.Contains(canonical, a); Assert.Contains(canonical, b);
        Assert.Contains("property=\"og:url\"", a); Assert.Contains("property=\"og:description\"", a);
        Assert.Contains("Alpha Processor 00", a); Assert.Contains("BreadcrumbList", a);
        Assert.Contains("hreflang=\"tr\"", a); Assert.Contains("hreflang=\"en\"", a);
        Assert.Contains("noindex,follow", a);
    }

    [Fact]
    public async Task EmptyBenchmarkPairRendersMissingDataWithoutPerformanceClaims()
    {
        await using var fixture = await CatalogTests.CatalogFixture.Create();
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PcBenchmarkDbContext>();
            db.Hardware.Add(new() { Kind = HardwareKind.Cpu, BrandId = 1, Model = "Empty result", Slug = "empty-result", IsPublished = true });
            await db.SaveChangesAsync();
        }
        using var client = fixture.CreateClient();
        var html = await client.GetStringAsync("/en/compare/cpu/empty-result/cpu-00");
        Assert.Contains("No data available", html); Assert.Contains("noindex,follow", html);
        Assert.Contains("No pair of verified", html);
    }

    [Fact]
    public void ComparerRejectsUnverifiedMissingAndWrongHardwareMeasurements()
    {
        foreach (var issue in new[] { "unverified", "date", "unit", "method", "scenario", "hardware", "kind", "different-unit", "different-measurement", "different-direction" })
        {
            var left = BenchmarkComparerTests.Product(1, BenchmarkComparerTests.Measurement(100));
            var right = BenchmarkComparerTests.Product(2, BenchmarkComparerTests.Measurement(120));
            var r = right.Benchmarks.Single();
            switch (issue)
            {
                case "unverified": r.IsComparable = false; break; case "date": r.MeasuredAt = null; break;
                case "unit": r.Metric.Unit = null; break; case "method": r.MethodologyVersion = ""; break;
                case "scenario": r.Scenario = ""; break; case "hardware": r.HardwareId = 99; break;
                case "kind": r.Metric.HardwareKind = HardwareKind.Gpu; break;
                case "different-unit": r.Metric.Unit = "seconds"; break;
                case "different-measurement": r.Metric.MeasurementType = "other"; break;
                case "different-direction": r.Metric.HigherIsBetter = false; break;
            }
            Assert.Empty(BenchmarkComparer.Compare(left, right));
        }
    }
}
