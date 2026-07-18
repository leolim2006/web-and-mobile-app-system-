using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;

namespace SportFacilityHub.Controllers
{
    /// <summary>Facility Usage & Maintenance Management (module e) - usage/check-in side.</summary>
    [Authorize]
    public class UsageController : Controller
    {
        private readonly IUsageService _usage;
        private readonly IFacilityService _facilities;

        public UsageController(IUsageService usage, IFacilityService facilities)
        {
            _usage = usage;
            _facilities = facilities;
        }

        public async Task<IActionResult> Index(int? facilityId)
        {
            ViewBag.FacilityId = facilityId;
            ViewBag.Facilities = await _facilities.ListAsync();
            return View(await _usage.ListLogsAsync(facilityId));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckIn(int facilityId, int? bookingId, string notes)
        {
            await _usage.CheckInAsync(facilityId, bookingId, notes);
            TempData["Success"] = "Checked in.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckOut(int usageLogId)
        {
            await _usage.CheckOutAsync(usageLogId);
            TempData["Success"] = "Checked out.";
            return RedirectToAction(nameof(Index));
        }
    }
}
