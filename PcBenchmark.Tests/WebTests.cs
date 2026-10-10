using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Services;

namespace PcBenchmark.Tests;

public sealed class WebTests : IClassFixture<WebFixture>
{
    private readonly WebFixture factory;
    public WebTests(WebFixture factory) => this.factory = factory;
    [Theory]
    [InlineData("/tr", "Doğru donanım.")]
    [InlineData("/en", "The right hardware.")]
    [InlineData("/tr/compare/cpu", "CPU karşılaştırma")]
    [InlineData("/en/compare/gpu", "GPU comparison")]
    [InlineData("/tr/pc-builder", "Bilgisayarını adım adım planla")]
    [InlineData("/en/hardware/ssd", "Explore SSD hardware")]
    [InlineData("/tr/about", "Veriye dayalı donanım kararları")]
    public async Task PagesRenderLocalizedWithoutDatabase(string url, string text)
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains(text, html);
        Assert.Contains("Content-Security-Policy", response.Headers.Select(h => h.Key));
        Assert.DoesNotContain("jquery", html, StringComparison.OrdinalIgnoreCase);
    }
    [Fact]
    public async Task SeoExcludesEmptyPagesAndIncludesOnlyContentInSitemap()
    {
        using var client = factory.CreateClient();
        Assert.Contains("name=\"robots\" content=\"noindex,follow\"", await client.GetStringAsync("/en/compare/cpu"));
        Assert.Contains("https://example.invalid/tr", await client.GetStringAsync("/tr"));
        var sitemap = await client.GetStringAsync("/sitemap.xml");
        Assert.Contains("https://example.invalid/en/about", sitemap);
        Assert.DoesNotContain("compare", sitemap);
        Assert.DoesNotContain("pc-builder", sitemap);
        Assert.Contains("Sitemap: https://example.invalid/sitemap.xml", await client.GetStringAsync("/robots.txt"));
    }
    [Fact]
    public async Task MissingHardwareReturns404AndFormsRequireAntiforgeryToken()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/tr/hardware/cpu/missing")).StatusCode);
        var englishMissing = await client.GetAsync("/en/hardware/cpu/missing");
        Assert.Equal(HttpStatusCode.NotFound, englishMissing.StatusCode);
        Assert.Contains("This page was not found", await englishMissing.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/language", new FormUrlEncodedContent(new Dictionary<string, string> { ["culture"] = "en" }))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/tr/pc-builder", new FormUrlEncodedContent([]))).StatusCode);
    }
    [Fact]
    public async Task LanguageSwitchPersistsPreferenceAndCannotRedirectOutsideSite()
    {
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });
        var html = await client.GetStringAsync("/tr/compare/cpu");
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        var response = await client.PostAsync("/language", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["culture"] = "en", ["returnUrl"] = "/tr/compare/cpu", ["__RequestVerificationToken"] = token }));
        Assert.Equal("/en/compare/cpu", response.Headers.Location?.ToString());
        Assert.Equal("/en", (await client.GetAsync("/")).Headers.Location?.ToString());
        var external = await client.PostAsync("/language", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["culture"] = "tr", ["returnUrl"] = "https://example.invalid", ["__RequestVerificationToken"] = token }));
        Assert.Equal("/tr", external.Headers.Location?.ToString());
    }
}
public sealed class WebFixture : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
            { ["Site:BaseUrl"] = "https://example.invalid", ["ConnectionStrings:PcBenchmark"] = "" }));
        builder.ConfigureServices(s =>
        {
            s.AddDataProtection().UseEphemeralDataProtectionProvider();
            s.AddScoped<IHardwareCatalog, EmptyHardwareCatalog>();
        });
    }
}
