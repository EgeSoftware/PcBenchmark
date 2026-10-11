using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PcBenchmark.Core.Models;
using PcBenchmark.Core.Services;
using PcBenchmark.Infrastructure.Data;
using PcBenchmark.Infrastructure.Services;

namespace PcBenchmark.Web.Controllers;

// JSON-only endpoints for the new categories; existing catalog views and filter routes stay separate.
public sealed class HardwareExpansionController(IHardwareCatalog catalog, PcBenchmarkDbContext db, HardwareExpansionOptions options) : Controller
{
    [HttpGet("{culture:regex(^tr$|^en$)}/api/hardware-expansion/{kind:regex(^motherboard$|^psu$|^case$|^cooler$)}")]
    public async Task<IActionResult> Catalog(string kind, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var page = await catalog.SearchPageAsync(PcBuildSlots.Supported[kind], new(PageSize: 100), cancellationToken);
        return Json(new { page.Availability, page.TotalCount, Items = page.Items.Select(h => new { h.Id, h.Name, h.Slug, Kind = kind,
            DetailPath = $"hardware/{kind}/{h.Slug}" }) });
    }

    [HttpGet("{culture:regex(^tr$|^en$)}/hardware/{kind:regex(^motherboard$|^psu$|^case$|^cooler$)}/{slug}")]
    [HttpGet("{culture:regex(^tr$|^en$)}/api/hardware-expansion/{kind:regex(^motherboard$|^psu$|^case$|^cooler$)}/{slug}")]
    public async Task<IActionResult> Detail(string kind, string slug, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (slug.Length > 180) return NotFound();
        var hardware = await catalog.FindAsync(PcBuildSlots.Supported[kind], slug, cancellationToken);
        if (hardware == null) return NotFound();
        var observations = options.ReadApprovedSchema ? await db.HardwareSpecificationEvidence.AsNoTracking().Include(e => e.Source)
            .Where(e => e.HardwareId == hardware.Id).ToListAsync(cancellationToken) : [];
        var evidence = observations.Where(e => HardwareExpansionRules.RightsApproved(e.Source) && HardwareExpansionRules.ValidEvidence(e))
            .Select(e => new { e.Field, Value = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(e.ValueJson), e.SourceUrl,
                e.ObservedAt, e.VerificationReference, Source = e.Source.Name, e.Source.License, e.Source.LicenseUrl, e.Source.Attribution }).ToArray();
        object? specifications = hardware.Kind switch
        {
            HardwareKind.Motherboard => hardware.Motherboard, HardwareKind.PowerSupply => hardware.PowerSupply,
            HardwareKind.Case => hardware.Case, HardwareKind.CpuCooler => hardware.CpuCooler, _ => null
        };
        return Json(new { hardware.Id, hardware.Slug, Name = HardwareContent.DisplayName(hardware), Kind = kind,
            Brand = hardware.Brand.Name, Specifications = specifications, Evidence = evidence });
    }
}
