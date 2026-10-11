using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using PcBenchmark.Core.Services;
using PcBenchmark.Web.Models;
using PcBenchmark.Web.Services;

namespace PcBenchmark.Web.Controllers;

public sealed class BuilderController(IHardwareCatalog catalog, IPcBuildService builds,
    SeoService seo, IStringLocalizer<SharedResource> l) : Controller
{
    [HttpGet("{culture:regex(^tr$|^en$)}/pc-builder", Name = "builder")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!TryReadQuery(out var state, out var addition)) return BadRequest();
        var result = await builds.ValidateAsync(state, cancellationToken);
        var culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        ViewData["Seo"] = seo.Create(l["BuilderTitle"], l["BuilderDescription"], Request.Path, false,
            [new(l["Home"], $"/{culture}"), new(l["Builder"], null)]);
        return View(new BuilderPage(result, Request.Query.Count > 0 && !addition, addition));
    }

    [HttpGet("{culture:regex(^tr$|^en$)}/pc-builder/search")]
    public async Task<IActionResult> Search(string? kind, string? q, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (kind == null || !PcBuildSlots.Supported.TryGetValue(kind, out var category) || q?.Length > 100
            || Request.Query["kind"].Count != 1 || Request.Query["q"].Count > 1) return BadRequest();
        var page = await catalog.SearchPageAsync(category, new(q, PageSize: 15), cancellationToken);
        return Json(new { availability = page.Availability.ToString(), items = page.Items.Take(15).Select(h =>
            new { h.Id, h.Name, kind, detailPath = $"hardware/{kind}/{h.Slug}" }) });
    }

    [HttpPost("{culture:regex(^tr$|^en$)}/pc-builder/validate")]
    [HttpPost("{culture:regex(^tr$|^en$)}/pc-builder")]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> Validate([FromBody] PcBuildState? state, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        if (!ModelState.IsValid || state == null || !state.HasValidShape()) return BadRequest();
        return Json(await builds.ValidateAsync(state, cancellationToken));
    }

    private bool TryReadQuery(out PcBuildState state, out bool addition)
    {
        state = new(); addition = false;
        var q = Request.Query;
        if (Request.QueryString.Value?.Length > 2048) return false;
        if (q.ContainsKey("add") || q.ContainsKey("slot"))
        {
            if (q.Count != 2 || q["add"].Count != 1 || q["slot"].Count != 1 ||
                !int.TryParse(q["add"], NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0 ||
                !PcBuildSlots.Supported.ContainsKey(q["slot"].ToString())) return false;
            state = q["slot"].ToString() switch
            { "cpu" => new() { Cpu = id }, "gpu" => new() { Gpu = id }, "ram" => new() { Ram = [id] },
              "ssd" => new() { Ssd = [id] }, "hdd" => new() { Hdd = [id] }, "motherboard" => new() { Motherboard = id },
              "psu" => new() { Psu = id }, "case" => new() { Case = id }, "cooler" => new() { Cooler = id }, _ => new() };
            addition = true; return true;
        }
        if (q.Keys.Any(key => key != "v" && !PcBuildSlots.Supported.ContainsKey(key))) return false;
        if (q.ContainsKey("v") && (q["v"].Count != 1 || q["v"] != "1")) return false;
        bool Read(string key, int max, out int[] ids)
        {
            ids = [];
            if (q[key].Count > max) return false;
            var found = new List<int>();
            foreach (var value in q[key])
            {
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0) return false;
                found.Add(id);
            }
            ids = found.ToArray(); return true;
        }
        if (!Read("cpu", 1, out var cpu) || !Read("gpu", 1, out var gpu) || !Read("ram", 4, out var ram)
            || !Read("ssd", 8, out var ssd) || !Read("hdd", 8, out var hdd)
            || !Read("motherboard", 1, out var board) || !Read("psu", 1, out var psu)
            || !Read("case", 1, out var enclosure) || !Read("cooler", 1, out var cooler)) return false;
        state = new() { Cpu = cpu.Length == 0 ? null : cpu[0], Gpu = gpu.Length == 0 ? null : gpu[0],
            Ram = ram, Ssd = ssd, Hdd = hdd, Motherboard = board.Length == 0 ? null : board[0],
            Psu = psu.Length == 0 ? null : psu[0], Case = enclosure.Length == 0 ? null : enclosure[0],
            Cooler = cooler.Length == 0 ? null : cooler[0] };
        return state.HasValidShape();
    }
}
