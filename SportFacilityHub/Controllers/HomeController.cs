using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;

namespace SportFacilityHub.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly IFacilityService _facilities;
        private readonly IBookingService _bookings;
        private readonly IUserService _users;

        public HomeController(IFacilityService facilities, IBookingService bookings, IUserService users)
        {
            _facilities = facilities;
            _bookings = bookings;
            _users = users;
        }

        public async Task<IActionResult> Index()
        {
            var allFacilities = await _facilities.ListAsync();
            ViewBag.Facilities = allFacilities;
            ViewBag.FacilityCount = allFacilities.Count;
            ViewBag.UserCount = (await _users.ListAsync()).Count;
            var allBookings = await _bookings.ListBookingsAsync();
            ViewBag.PendingCount = allBookings.Count(b => b.Status == "Pending");
            ViewBag.ApprovedCount = allBookings.Count(b => b.Status == "Approved");
            ViewBag.UtilizationReport = await _facilities.UtilizationReportAsync();
            ViewBag.Upcoming = await _bookings.UpcomingBookingsAsync(3);
            return View();
        }

        public IActionResult Error() => View();
    }
}
