using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// The very first page a visitor sees: "Are you a Member or Staff/Admin?"
    /// Sends them to the right login screen instead of guessing. If they're
    /// already signed in under either scheme, skips straight to their
    /// dashboard instead of showing the chooser again.
    /// </summary>
    public class EntryController : Controller
    {
        private readonly IFacilityService _facilities;

        public EntryController(IFacilityService facilities) => _facilities = facilities;

        public async Task<IActionResult> Index()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");

            var memberAuth = await HttpContext.AuthenticateAsync(MemberAccountController.SchemeName);
            if (memberAuth?.Succeeded == true)
                return RedirectToAction("Dashboard", "Member");

            ViewBag.Facilities = await _facilities.ListAsync();
            return View();
        }
    }
}
