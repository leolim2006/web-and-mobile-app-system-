using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;
using SportFacilityHub.ViewModels;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// Staff-side booking management. Covers Room Reservation (a), Sports &
    /// Recreation Booking (b), and Equipment Booking (c) - all three share
    /// this one engine, filtered by the related Facility's Category, the
    /// same way BookingManager did in the desktop app.
    /// </summary>
    [Authorize]
    public class BookingsController : Controller
    {
        private readonly IBookingService _bookings;
        private readonly IFacilityService _facilities;
        private readonly IUserService _users;

        public BookingsController(IBookingService bookings, IFacilityService facilities, IUserService users)
        {
            _bookings = bookings;
            _facilities = facilities;
            _users = users;
        }

        public async Task<IActionResult> Index(string category, string status, string q)
        {
            ViewBag.Category = category ?? "All";
            ViewBag.Status = status ?? "All";
            ViewBag.Query = q;
            return View(await _bookings.ListBookingsAsync(category, status, q));
        }

        // Feeds the calendar/timeline picker on Create/Reschedule - the web
        // equivalent of DateTimeRangePicker's booked_provider callback.
        [HttpGet]
        public async Task<IActionResult> DayAvailability(int facilityId, DateTime date, int? ignoreBookingId)
        {
            var ranges = await _bookings.GetBookedRangesAsync(facilityId, date, ignoreBookingId);
            return Json(ranges.Select(r => new { start = r.Start.ToString(@"hh\:mm"), end = r.End.ToString(@"hh\:mm") }));
        }

        public async Task<IActionResult> Details(int id)
        {
            var booking = await _bookings.GetBookingAsync(id);
            if (booking == null) return NotFound();
            var (allowed, reason) = _bookings.CanReschedule(booking);
            ViewBag.CanReschedule = allowed;
            ViewBag.RescheduleReason = reason;
            return View(booking);
        }

        private async Task PopulateDropdownsAsync()
        {
            ViewBag.Facilities = await _facilities.ListAsync();
            ViewBag.Users = await _users.ListAsync();
        }

        public async Task<IActionResult> Create()
        {
            await PopulateDropdownsAsync();
            return View(new BookingCreateViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BookingCreateViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await PopulateDropdownsAsync();
                return View(model);
            }
            try
            {
                var booking = await _bookings.CreateBookingAsync(
                    model.FacilityId, model.UserId, model.BookingDate, model.StartTime, model.EndTime, model.Purpose);
                TempData["Success"] = "Booking created.";
                return RedirectToAction(nameof(Details), new { id = booking.Id });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                await PopulateDropdownsAsync();
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            try { await _bookings.UpdateStatusAsync(id, "Approved"); TempData["Success"] = "Booking approved."; }
            catch (InvalidOperationException ex) { TempData["Error"] = ex.Message; }
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            await _bookings.CancelAsync(id);
            TempData["Success"] = "Booking cancelled.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Complete(int id)
        {
            await _bookings.UpdateStatusAsync(id, "Completed");
            TempData["Success"] = "Booking marked completed.";
            return RedirectToAction(nameof(Details), new { id });
        }

        public async Task<IActionResult> Reschedule(int id)
        {
            var booking = await _bookings.GetBookingAsync(id);
            if (booking == null) return NotFound();

            var (allowed, reason) = _bookings.CanReschedule(booking);
            if (!allowed)
            {
                TempData["Error"] = reason;
                return RedirectToAction(nameof(Details), new { id });
            }

            return View(new RescheduleViewModel
            {
                BookingId = booking.Id,
                FacilityId = booking.FacilityId,
                BookingDate = booking.BookingDate,
                StartTime = booking.StartTime,
                EndTime = booking.EndTime
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reschedule(RescheduleViewModel model)
        {
            if (!ModelState.IsValid) return View(model);
            try
            {
                await _bookings.RescheduleAsync(model.BookingId, model.BookingDate, model.StartTime, model.EndTime);
                TempData["Success"] = "Booking rescheduled.";
                return RedirectToAction(nameof(Details), new { id = model.BookingId });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(model);
            }
        }
    }
}
