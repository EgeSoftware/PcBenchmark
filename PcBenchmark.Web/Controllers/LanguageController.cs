using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace PcBenchmark.Web.Controllers;

public sealed partial class LanguageController : Controller
{
    [HttpPost("/language")]
    public IActionResult Change(string culture, string? returnUrl)
    {
        if (culture is not ("tr" or "en")) return BadRequest();
        Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), HttpOnly = true,
                Secure = Request.IsHttps, SameSite = SameSiteMode.Lax, IsEssential = true });
        var target = Url.IsLocalUrl(returnUrl) ? returnUrl! : $"/{culture}";
        target = CulturePath().IsMatch(target) ? CulturePath().Replace(target, "/" + culture, 1) : $"/{culture}";
        return LocalRedirect(target);
    }
    [GeneratedRegex("^/(tr|en)(?=/|\\?|$)")]
    private static partial Regex CulturePath();
}
