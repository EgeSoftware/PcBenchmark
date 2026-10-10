using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Web.Models;
using PcBenchmark.Web.Services;

namespace PcBenchmark.Web.Controllers;

public sealed class HardwareController(IHardwareCatalog catalog, SeoService seo, IStringLocalizer<SharedResource> l) : Controller
{
    private string Culture => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    [HttpGet("{culture:regex(^tr$|^en$)}/hardware/{kind:regex(^cpu$|^gpu$|^ram$|^ssd$)}", Name = "catalog")]
    public async Task<IActionResult> Catalog(string kind, string? q, CancellationToken cancellationToken)
    {
        var type = Enum.Parse<HardwareKind>(kind, true);
        ViewData["Seo"] = seo.Create(l["CatalogTitle", kind.ToUpperInvariant()], l["CatalogDescription"], Request.Path, false,
            [new(l["Home"], $"/{Culture}"), new(kind.ToUpperInvariant(), null)]);
        return View(new CatalogView(type, q?.Length > 100 ? q[..100] : q, await catalog.SearchAsync(type, q, cancellationToken)));
    }
    [HttpGet("{culture:regex(^tr$|^en$)}/hardware/{kind:regex(^cpu$|^gpu$)}/{slug}", Name = "detail")]
    public async Task<IActionResult> Detail(string kind, string slug, CancellationToken cancellationToken)
    {
        if (slug.Length > 180) return NotFound();
        var type = Enum.Parse<HardwareKind>(kind, true);
        var h = await catalog.FindAsync(type, slug, cancellationToken);
        if (h is null) return NotFound();
        var name = h.Brand.Name + " " + h.Model;
        var description = h.Translations.FirstOrDefault(t => t.Culture == Culture)?.Description;
        ViewData["Seo"] = seo.Create(l["DetailTitle", name], description ?? l["DetailDescription", name], Request.Path,
            HardwareContent.HasIndexableContent(h),
            [new(l["Home"], $"/{Culture}"), new(kind.ToUpperInvariant(), $"/{Culture}/hardware/{kind}"), new(name, null)],
            new Dictionary<string, object?> { ["@context"] = "https://schema.org", ["@type"] = "Product", ["name"] = name,
                ["brand"] = new { name = h.Brand.Name }, ["manufacturer"] = new { name = h.Manufacturer.Name },
                ["url"] = seo.Absolute(Request.Path) });
        var alternatives = await catalog.SearchAsync(type, null, cancellationToken);
        return View(new DetailPage(h, alternatives.Items.Where(x => x.Id != h.Id).Take(6).ToList()));
    }
    [HttpGet("{culture:regex(^tr$|^en$)}/compare/{kind:regex(^cpu$|^gpu$)}/{left?}/{right?}", Name = "compare")]
    public async Task<IActionResult> Compare(string kind, string? left, string? right, CancellationToken cancellationToken)
    {
        var type = Enum.Parse<HardwareKind>(kind, true);
        if (left?.Length > 180 || right?.Length > 180) return NotFound();
        var a = string.IsNullOrWhiteSpace(left) ? null : await catalog.FindAsync(type, left, cancellationToken);
        var b = string.IsNullOrWhiteSpace(right) ? null : await catalog.FindAsync(type, right, cancellationToken);
        if ((!string.IsNullOrWhiteSpace(left) && a is null) || (!string.IsNullOrWhiteSpace(right) && b is null)) return NotFound();
        if (a is not null && b is not null && a.Id == b.Id) ModelState.AddModelError("", l["ChooseDifferent"]);
        if (a is not null && b is not null && a.Id != b.Id && !RouteData.Values.ContainsKey("left"))
            return RedirectToRoute("compare", new { culture = Culture, kind, left = a.Slug, right = b.Slug });
        var results = a is not null && b is not null ? BenchmarkComparer.Compare(a, b) : [];
        var title = a is not null && b is not null ? l["VersusTitle", a.Brand.Name + " " + a.Model, b.Brand.Name + " " + b.Model]
            : l["CompareTitle", kind.ToUpperInvariant()];
        ViewData["Seo"] = seo.Create(title, l["CompareDescription"], Request.Path, results.Count > 0,
            [new(l["Home"], $"/{Culture}"), new(l["CompareTitle", kind.ToUpperInvariant()], null)]);
        return View(new ComparePage(type, await catalog.SearchAsync(type, null, cancellationToken), a, b, results));
    }
}
