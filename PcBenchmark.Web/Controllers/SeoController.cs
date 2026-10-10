using System.Xml.Linq;
using Microsoft.AspNetCore.Mvc;
using PcBenchmark.Core.Services;
using PcBenchmark.Web.Services;

namespace PcBenchmark.Web.Controllers;

public sealed class SeoController(IHardwareCatalog catalog, SeoService seo) : Controller
{
    [HttpGet("/robots.txt")]
    public IActionResult Robots() => Content(seo.BaseUrl is { } root
        ? $"User-agent: *\nAllow: /\nDisallow: /error\nDisallow: /language\nDisallow: /*?\nSitemap: {root}/sitemap.xml\n"
        : "User-agent: *\nDisallow: /\n", "text/plain");
    [HttpGet("/sitemap.xml")]
    public async Task<IActionResult> Sitemap(CancellationToken cancellationToken)
    {
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var root = new XElement(ns + "urlset");
        if (seo.BaseUrl is not null)
        {
            foreach (var culture in new[] { "tr", "en" })
            {
                root.Add(new XElement(ns + "url", new XElement(ns + "loc", seo.Absolute($"/{culture}"))));
                root.Add(new XElement(ns + "url", new XElement(ns + "loc", seo.Absolute($"/{culture}/about"))));
            }
            foreach (var h in await catalog.IndexableAsync(cancellationToken))
                foreach (var culture in new[] { "tr", "en" })
                    root.Add(new XElement(ns + "url", new XElement(ns + "loc", seo.Absolute($"/{culture}/hardware/{h.Kind.ToString().ToLowerInvariant()}/{h.Slug}")),
                        new XElement(ns + "lastmod", h.UpdatedAt.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))));
        }
        return Content(new XDocument(root).ToString(), "application/xml");
    }
}
