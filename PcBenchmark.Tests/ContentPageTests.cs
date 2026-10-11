using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Web.Services;

namespace PcBenchmark.Tests;

// All numbers and product names in this file are isolated test fixtures, never application seed data.
public sealed class ContentPageTests
{
    [Fact]
    public async Task DataBackedTemplatesRenderSourcesSpecificationsAndSchema()
    {
        using var factory = new ContentFixture(); using var client = factory.CreateClient();
        var detail = WebUtility.HtmlDecode(await client.GetStringAsync("/en/hardware/cpu/test-fixture-1"));
        Assert.Contains("Test fixture 1", detail);
        Assert.Contains("100.00", detail);
        Assert.Contains("Test source", detail);
        Assert.Contains("\"@type\":\"Product\"", detail);
        Assert.Contains("\"@type\":\"ListItem\"", detail);
        Assert.Contains("name=\"robots\" content=\"index,follow\"", detail);
        var comparison = WebUtility.HtmlDecode(await client.GetStringAsync("/en/compare/cpu/test-fixture-1/test-fixture-2"));
        Assert.Contains("+20.0%", comparison);
        Assert.Contains("Test source", comparison);
        var home = WebUtility.HtmlDecode(await client.GetStringAsync("/en"));
        Assert.Contains("/en/compare/cpu/test-fixture-1/test-fixture-2", home);
    }
    [Fact]
    public async Task QuerySelectionsRedirectToReadableComparisonRoute()
    {
        using var factory = new ContentFixture(); using var client = factory.CreateClient(new() { AllowAutoRedirect = false });
        var response = await client.GetAsync("/en/compare/cpu?left=test-fixture-1&right=test-fixture-2");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/en/compare/cpu/test-fixture-1/test-fixture-2", response.Headers.Location?.ToString());
        var same = await client.GetAsync("/en/compare/cpu/test-fixture-1/test-fixture-1");
        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
        Assert.Contains("Select two different components", await same.Content.ReadAsStringAsync());
    }
    [Fact]
    public void EmptySpecificationsAndUnconfiguredDomainCannotBeIndexed()
    {
        var hardware = BenchmarkComparerTests.Product(1); hardware.Cpu = new() { HardwareId = 1 };
        Assert.False(HardwareContent.HasIndexableContent(hardware));
        hardware.Cpu.Cores = 8; Assert.True(HardwareContent.HasIndexableContent(hardware));
        var seo = new SeoService(Options.Create(new SiteOptions()));
        Assert.Null(seo.Create("Title", "Description", "/en", true).Canonical);
        Assert.False(seo.Create("Title", "Description", "/en", true).Indexable);
        Assert.Null(new SeoService(Options.Create(new SiteOptions { BaseUrl = "http://example.invalid" })).BaseUrl);
    }
    private sealed class ContentFixture : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
                { ["Site:BaseUrl"] = "https://example.invalid", ["ConnectionStrings:PcBenchmark"] = "" }));
            builder.ConfigureServices(s => { s.AddDataProtection().UseEphemeralDataProtectionProvider(); s.AddSingleton<IHardwareCatalog, FixtureCatalog>(); });
        }
    }
    private sealed class FixtureCatalog : IHardwareCatalog
    {
        private readonly List<Hardware> hardware;
        public FixtureCatalog()
        {
            hardware = [BenchmarkComparerTests.Product(1, BenchmarkComparerTests.Measurement(100)), BenchmarkComparerTests.Product(2, BenchmarkComparerTests.Measurement(120))];
            foreach (var h in hardware)
            {
                h.Brand = new() { Name = "Test brand" }; h.Manufacturer = new() { Name = "Test manufacturer" };
                h.IsPublished = true; h.Cpu = new() { HardwareId = h.Id, Cores = 8, Threads = 16 };
                h.UpdatedAt = DateTimeOffset.UtcNow;
                foreach (var b in h.Benchmarks) b.Source = new() { Name = "Test source", ReferenceUrl = "https://example.invalid/test-only" };
            }
        }
        public Task<Hardware?> FindAsync(HardwareKind kind, string slug, CancellationToken cancellationToken) => Task.FromResult(hardware.FirstOrDefault(h => h.Kind == kind && h.Slug == slug));
        public Task<CatalogPage> SearchAsync(HardwareKind kind, string? query, CancellationToken cancellationToken) => SearchAsync(kind, query, null, cancellationToken);
        public Task<CatalogPage> SearchAsync(HardwareKind kind, string? query, IReadOnlyCollection<string>? brands, CancellationToken cancellationToken) => Task.FromResult(new CatalogPage(CatalogAvailability.Available,
            hardware.Where(h => h.Kind == kind).Select(h => new HardwareOption(h.Id, h.Slug, h.Model, h.Kind)).ToList()));
        public Task<IReadOnlyList<ComparisonLink>> PopularAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<ComparisonLink>>([new(new(1, hardware[0].Slug, hardware[0].Model, HardwareKind.Cpu), new(2, hardware[1].Slug, hardware[1].Model, HardwareKind.Cpu))]);
        public Task<IReadOnlyList<Hardware>> IndexableAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Hardware>>(hardware);
    }
}
