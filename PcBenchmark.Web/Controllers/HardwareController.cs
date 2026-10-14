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
    public async Task<IActionResult> Catalog(string kind, string? q, CancellationToken cancellationToken, string[]? clockRanges = null,
        int page = 1, int pageSize = 24, int[]? brandIds = null, int[]? coreCounts = null, string[]? sockets = null, string sort = "az")
    {
        sort = sort?.ToLowerInvariant() ?? "az";
        if (!ModelState.IsValid || page < 1 || pageSize is < 1 or > 100 || brandIds?.Any(id => id <= 0) == true || !CatalogSort.IsValid(sort))
            return BadRequest(l["InvalidCatalogFilters"].Value);
        var type = Enum.Parse<HardwareKind>(kind, true);
        var nameFilters = Request.Query
            .Where(parameter => CatalogQuery.ValidNameFilterKeys.Contains(parameter.Key))
            .ToDictionary(
                parameter => parameter.Key,
                parameter => (IReadOnlyCollection<string>)parameter.Value
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Select(value => value!)
                    .ToArray(),
                StringComparer.OrdinalIgnoreCase);
        var request = new CatalogQuery(
            q, page, pageSize, brandIds, sort, coreCounts, sockets, clockRanges, nameFilters)
            .Normalize();
        ViewData["Seo"] = seo.Create(l["CatalogTitle", kind.ToUpperInvariant()], l["CategoryCatalogDescription", kind.ToUpperInvariant()], Request.Path, false,
            [new(l["Home"], $"/{Culture}"), new(kind.ToUpperInvariant(), null)]);
        return View(new CatalogView(type, request.Search, await catalog.SearchPageAsync(type, request, cancellationToken), request));
    }
    [HttpGet("{culture:regex(^tr$|^en$)}/hardware/{kind:regex(^cpu$|^gpu$|^ram$|^ssd$|^hdd$|^usb$)}/search", Name = "hardware-search")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Search(string kind, string? q, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || q == null || q.Length > 100) return BadRequest(l["SearchLength"].Value);
        var request = new CatalogQuery(q, PageSize: 15).Normalize();
        if (request.Search is not { Length: >= 2 }) return BadRequest(l["SearchLength"].Value);
        var page = await catalog.SearchPageAsync(Enum.Parse<HardwareKind>(kind, true), request, cancellationToken);
        if (page.Availability != CatalogAvailability.Available) return StatusCode(503);
        return Json(page.Items.Take(15).Select(h => new { h.Id, h.Slug, h.Name, Kind = h.Kind.ToString().ToLowerInvariant() }));
    }
    [HttpGet("{culture:regex(^tr$|^en$)}/hardware/{kind:regex(^cpu$|^gpu$|^ram$|^ssd$|^hdd$|^usb$)}/selection")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Selection(string kind, [FromQuery] string[] slugs, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || slugs.Length is < 1 or > 2 || slugs.Any(s => !ValidSlug(s))
            || slugs.Distinct(StringComparer.Ordinal).Count() != slugs.Length) return BadRequest();
        var products = new List<HardwareOption>();
        foreach (var slug in slugs)
        {
            var h = await catalog.FindAsync(Enum.Parse<HardwareKind>(kind, true), slug, cancellationToken);
            if (h == null) return NotFound();
            products.Add(new(h.Id, h.Slug, HardwareContent.DisplayName(h), h.Kind));
        }
        return Json(products.Select(h => new { h.Id, h.Slug, h.Name, Kind = h.Kind.ToString().ToLowerInvariant() }));
    }
    [HttpGet("{culture:regex(^tr$|^en$)}/hardware/{kind:regex(^cpu$|^gpu$|^ram$|^ssd$|^hdd$|^usb$)}/{slug}", Name = "detail")]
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
            new Dictionary<string, object?>
            {
                ["@context"] = "https://schema.org",
                ["@type"] = "Product",
                ["name"] = name,
                ["brand"] = new { name = h.Brand.Name },
                ["manufacturer"] = h.Manufacturer == null ? null : new { name = h.Manufacturer.Name },
                ["url"] = seo.Absolute(Request.Path)
            });
        var alternatives = await catalog.SearchAsync(type, null, null, cancellationToken);
        return View(new DetailPage(h, alternatives.Items.Where(x => x.Id != h.Id).Take(6).ToList()));
    }
    [HttpGet("{culture:regex(^tr$|^en$)}/compare/{kind:regex(^cpu$|^gpu$|^ram$|^ssd$|^hdd$|^usb$)}/{left?}/{right?}", Name = "compare")]
    public async Task<IActionResult> Compare(string kind, string? left, string? right, CancellationToken cancellationToken, string? q = null)
    {
        var type = Enum.Parse<HardwareKind>(kind, true);
        if (!ModelState.IsValid) return BadRequest();
        if ((left != null && !ValidSlug(left)) || (right != null && !ValidSlug(right))) return NotFound();
        var a = string.IsNullOrWhiteSpace(left) ? null : await catalog.FindAsync(type, left, cancellationToken);
        var b = string.IsNullOrWhiteSpace(right) ? null : await catalog.FindAsync(type, right, cancellationToken);
        if ((!string.IsNullOrWhiteSpace(left) && a is null) || (!string.IsNullOrWhiteSpace(right) && b is null)) return NotFound();
        if (a is not null && b is not null && a.Id == b.Id) return BadRequest(l["ChooseDifferent"].Value);
        if (a is not null && b is not null && a.Id != b.Id && !RouteData.Values.ContainsKey("left"))
            return RedirectToRoute("compare", new { culture = Culture, kind, left = a.Slug, right = b.Slug });
        var results = a is not null && b is not null ? BenchmarkComparer.Compare(a, b) : [];
        var title = a is not null && b is not null ? l["VersusTitle", HardwareContent.DisplayName(a), HardwareContent.DisplayName(b)]
            : l["CompareTitle", kind.ToUpperInvariant()];
        var canonical = a is not null && b is not null
            ? $"/{Culture}/compare/{kind}/" + (string.CompareOrdinal(a.Slug, b.Slug) <= 0 ? $"{a.Slug}/{b.Slug}" : $"{b.Slug}/{a.Slug}")
            : $"/{Culture}/compare/{kind}";
        ViewData["Seo"] = seo.Create(title, a is not null && b is not null ? l["PairDescription", HardwareContent.DisplayName(a), HardwareContent.DisplayName(b)] : l["CompareDescription"], canonical,
            results.Count > 0 && a != null && b != null && HardwareContent.HasIndexableContent(a) && HardwareContent.HasIndexableContent(b),
            [new(l["Home"], $"/{Culture}"), new(l["CompareTitle", kind.ToUpperInvariant()], null)]);
        var choices = new CatalogQuery(q, PageSize: 15).Normalize();
        return View(new ComparePage(type, await catalog.SearchPageAsync(type, choices, cancellationToken), a, b, results, choices.Search));
    }
    private static bool ValidSlug(string slug) => slug.Length is > 0 and <= 180
        && System.Text.RegularExpressions.Regex.IsMatch(slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$");
}
