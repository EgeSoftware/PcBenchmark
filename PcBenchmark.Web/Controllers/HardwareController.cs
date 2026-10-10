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
    [HttpGet("{culture:regex(^tr$|^en$)}/hardware/{kind:regex(^cpu$|^gpu$|^ram$|^ssd$|^hdd$|^usb$)}", Name = "catalog")]
    public async Task<IActionResult> Catalog(string kind, string? q, CancellationToken cancellationToken,
        int page = 1, int pageSize = 24, int? brandId = null, string sort = "az")
    {
        sort = sort?.ToLowerInvariant() ?? "az";
        if (!ModelState.IsValid || page < 1 || pageSize is < 1 or > 100 || brandId <= 0 || sort is not ("az" or "za"))
            return BadRequest(l["InvalidCatalogFilters"].Value);
        var type = Enum.Parse<HardwareKind>(kind, true);
        var request = new CatalogQuery(q, page, pageSize, brandId, sort).Normalize();
        ViewData["Seo"] = seo.Create(l["CatalogTitle", kind.ToUpperInvariant()], l["CatalogDescription"], Request.Path, false,
            [new(l["Home"], $"/{Culture}"), new(kind.ToUpperInvariant(), null)]);
        return View(new CatalogView(type, request.Search, await catalog.SearchPageAsync(type, request, cancellationToken), request));
    }
    [HttpGet("{culture:regex(^tr$|^en$)}/hardware/{kind:regex(^cpu$|^gpu$)}/{slug}", Name = "detail")]
    public async Task<IActionResult> Detail(string kind, string slug, CancellationToken cancellationToken)
    {
        if (slug.Length > 180) return NotFound();
        var type = Enum.Parse<HardwareKind>(kind, true);
        var h = await catalog.FindAsync(type, slug, cancellationToken);
        if (h is null) return NotFound();
        var name = HardwareContent.DisplayName(h);
        var description = h.Translations.FirstOrDefault(t => t.Culture == Culture)?.Description;
        ViewData["Seo"] = seo.Create(l["DetailTitle", name], description ?? l["DetailDescription", name], Request.Path,
            HardwareContent.HasIndexableContent(h),
            [new(l["Home"], $"/{Culture}"), new(kind.ToUpperInvariant(), $"/{Culture}/hardware/{kind}"), new(name, null)],
            new Dictionary<string, object?> { ["@context"] = "https://schema.org", ["@type"] = "Product", ["name"] = name,
                ["brand"] = new { name = h.Brand.Name }, ["manufacturer"] = h.Manufacturer == null ? null : new { name = h.Manufacturer.Name },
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
        var title = a is not null && b is not null ? l["VersusTitle", HardwareContent.DisplayName(a), HardwareContent.DisplayName(b)]
            : l["CompareTitle", kind.ToUpperInvariant()];
        ViewData["Seo"] = seo.Create(title, l["CompareDescription"], Request.Path, results.Count > 0,
            [new(l["Home"], $"/{Culture}"), new(l["CompareTitle", kind.ToUpperInvariant()], null)]);
        return View(new ComparePage(type, await catalog.SearchAsync(type, null, cancellationToken), a, b, results));
    }
}
