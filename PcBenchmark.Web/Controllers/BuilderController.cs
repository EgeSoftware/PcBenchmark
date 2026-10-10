using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Web.Models;
using PcBenchmark.Web.Services;

namespace PcBenchmark.Web.Controllers;

public sealed class BuilderController(IHardwareCatalog catalog, ICompatibilityService compatibility,
    SeoService seo, IStringLocalizer<SharedResource> l) : Controller
{
    [HttpGet("{culture:regex(^tr$|^en$)}/pc-builder", Name = "builder")]
    public Task<IActionResult> Index(CancellationToken cancellationToken) => RenderAsync(new(), false, cancellationToken);
    [HttpPost("{culture:regex(^tr$|^en$)}/pc-builder")]
    public Task<IActionResult> Save(BuildForm form, CancellationToken cancellationToken) => RenderAsync(form, true, cancellationToken);
    private async Task<IActionResult> RenderAsync(BuildForm form, bool submitted, CancellationToken cancellationToken)
    {
        var catalogs = new Dictionary<HardwareKind, CatalogPage>();
        foreach (var kind in Enum.GetValues<HardwareKind>()) catalogs[kind] = await catalog.SearchAsync(kind, null, null, cancellationToken);
        var selected = new Dictionary<HardwareKind, Hardware?>();
        foreach (var (kind, slug) in new[] { (HardwareKind.Cpu, form.Cpu), (HardwareKind.Gpu, form.Gpu), (HardwareKind.Ram, form.Ram),
            (HardwareKind.Ssd, form.Ssd), (HardwareKind.Motherboard, form.Motherboard) })
        {
            selected[kind] = null;
            if (string.IsNullOrEmpty(slug)) continue;
            if (slug.Length > 180 || !catalogs[kind].Items.Any(h => h.Slug == slug)) ModelState.AddModelError(kind.ToString(), l["InvalidSelection"]);
            else selected[kind] = await catalog.FindAsync(kind, slug, cancellationToken);
        }
        var assessment = submitted && ModelState.IsValid
            ? await compatibility.AssessAsync(new(selected[HardwareKind.Cpu], selected[HardwareKind.Gpu], selected[HardwareKind.Ram], selected[HardwareKind.Ssd], selected[HardwareKind.Motherboard]), cancellationToken)
            : null;
        ViewData["Seo"] = seo.Create(l["BuilderTitle"], l["BuilderDescription"], Request.Path, false,
            [new(l["Home"], $"/{CultureInfo.CurrentUICulture.TwoLetterISOLanguageName}"), new(l["Builder"], null)]);
        return View("Index", new BuilderPage(form, catalogs, assessment));
    }
}
