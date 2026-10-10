using System.Globalization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using PcBenchmark.Core.Services;
using PcBenchmark.Web.Models;
using PcBenchmark.Web.Services;

namespace PcBenchmark.Web.Controllers;

public sealed class HomeController(IHardwareCatalog catalog, SeoService seo, IStringLocalizer<SharedResource> l) : Controller
{
    [HttpGet("{culture:regex(^tr$|^en$)}", Name = "home")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Seo"] = seo.Create(l["HomeTitle"], l["HomeDescription"], Request.Path, true);
        return View(new HomePage(await catalog.PopularAsync(cancellationToken)));
    }
    [Route("/error/{statusCode:int?}")]
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? statusCode)
    {
        var originalPath = HttpContext.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath
            ?? HttpContext.Features.Get<IExceptionHandlerPathFeature>()?.Path ?? Request.Path.Value;
        var requestedCulture = originalPath?.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (requestedCulture is "tr" or "en")
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(requestedCulture);
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
        }
        Response.StatusCode = statusCode ?? 500;
        ViewData["Seo"] = seo.Create(l["ErrorTitle"], l["ErrorDescription"], Request.Path, false);
        return View(new ErrorPage(Response.StatusCode, HttpContext.TraceIdentifier));
    }
    [HttpGet("{culture:regex(^tr$|^en$)}/about", Name = "about")]
    public IActionResult About()
    {
        ViewData["Seo"] = seo.Create(l["AboutTitle"], l["AboutDescription"], Request.Path, true,
            [new(l["Home"], $"/{CultureInfo.CurrentUICulture.TwoLetterISOLanguageName}"), new(l["About"], null)]);
        return View();
    }
}
