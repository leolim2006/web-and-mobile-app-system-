using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;

namespace SportFacilityHub.Controllers
{
    /// <summary>Facility Usage & Maintenance Management (module e) - maintenance side.</summary>
    [Authorize]
    public class MaintenanceController : Controller
    {
        private readonly IMaintenanceService _maintenance;
        private readonly IFacilityService _facilities;

        public MaintenanceController(IMaintenanceService maintenance, IFacilityService facilities)
        {
            _maintenance = maintenance;
            _facilities = facilities;
        }

        public async Task<IActionResult> Index(int? facilityId, string status)
        {
            ViewBag.FacilityId = facilityId;
            ViewBag.Status = status ?? "All";
            ViewBag.Facilities = await _facilities.ListAsync();
            return View(await _maintenance.ListLogsAsync(facilityId, status));
        }

        public async Task<IActionResult> Create()
        {
            ViewBag.Facilities = await _facilities.ListAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int facilityId, string description, string reportedBy, DateTime? logDate)
        {
            try
            {
                await _maintenance.LogIssueAsync(facilityId, description, reportedBy, logDate);
                TempData["Success"] = "Maintenance issue logged; facility flagged as Under Maintenance.";
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                ViewBag.Facilities = await _facilities.ListAsync();
                return View();
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, string status)
        {
            await _maintenance.UpdateStatusAsync(id, status);
            TempData["Success"] = status == "Resolved"
                ? "Marked resolved; facility condition restored to Good."
                : "Status updated.";
            return RedirectToAction(nameof(Index));
        }
    }
}
