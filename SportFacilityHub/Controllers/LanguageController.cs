using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// Single action, reachable from any page (no [Authorize] - the
    /// language switcher works before login too): sets the ASP.NET Core
    /// culture cookie and reloads whatever page the person was on. That
    /// cookie is what every subsequent request's localization middleware
    /// reads to pick English/Bahasa Melayu/Mandarin - the switch really is
    /// a single cookie write, not a per-page setting.
    ///
    /// Deliberately NOT [ValidateAntiForgeryToken]: this only ever writes a
    /// UI preference cookie, never anything sensitive, so there's nothing
    /// for CSRF protection to actually protect here - and requiring it
    /// caused a raw "HTTP ERROR 400" page instead of just switching the
    /// language, which is a worse failure mode than the (nonexistent) risk
    /// it was guarding against.
    /// </summary>
    public class LanguageController : Controller
    {
        [HttpPost]
        public IActionResult SetLanguage(string culture, string returnUrl)
        {
            // Reject anything that isn't one of our three real cultures
            // instead of trusting the posted value outright.
            var supported = new[] { "en", "ms", "zh-CN" };
            if (string.IsNullOrEmpty(culture) || Array.IndexOf(supported, culture) < 0)
                culture = "en";

            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
                new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true }
            );

            // Never let a malformed/missing returnUrl turn into an error
            // page - always land somewhere valid instead.
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);
            return RedirectToAction("Index", "Entry");
        }
    }
}
