using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;
using SportFacilityHub.ViewModels;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// The student-facing self-service portal: browse facilities, make and
    /// manage their own bookings, and edit their profile (password, profile
    /// picture). Equivalent to the desktop app's separate StudentApp.
    /// </summary>
    [Authorize(AuthenticationSchemes = StudentAccountController.SchemeName)]
    public class StudentController : Controller
    {
        private readonly IFacilityService _facilities;
        private readonly IBookingService _bookings;
        private readonly IUserService _users;
        private readonly IStudentAuthService _studentAuth;
        private readonly IWebHostEnvironment _env;

        public StudentController(IFacilityService facilities, IBookingService bookings,
            IUserService users, IStudentAuthService studentAuth, IWebHostEnvironment env)
        {
            _facilities = facilities;
            _bookings = bookings;
            _users = users;
            _studentAuth = studentAuth;
            _env = env;
        }

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        public async Task<IActionResult> Dashboard()
        {
            var myBookings = await _bookings.ListBookingsForUserAsync(CurrentUserId);
            ViewBag.Upcoming = myBookings.Where(b => b.Status == "Approved" && b.BookingDate >= DateTime.Today)
                                         .OrderBy(b => b.BookingDate).Take(5).ToList();
            ViewBag.PendingCount = myBookings.Count(b => b.Status == "Pending");
            return View(myBookings);
        }

        public async Task<IActionResult> Browse(string category)
        {
            ViewBag.Category = category ?? "All";
            return View(await _facilities.ListAsync(category));
        }

        // Feeds the calendar/timeline picker on Book.cshtml - the web
        // equivalent of DateTimeRangePicker's booked_provider callback.
        [HttpGet]
        public async Task<IActionResult> DayAvailability(int facilityId, DateTime date)
        {
            var ranges = await _bookings.GetBookedRangesAsync(facilityId, date);
            return Json(ranges.Select(r => new { start = r.Start.ToString(@"hh\:mm"), end = r.End.ToString(@"hh\:mm") }));
        }

        public async Task<IActionResult> Book(int facilityId)
        {
            var facility = await _facilities.GetAsync(facilityId);
            if (facility == null) return NotFound();
            ViewBag.Facility = facility;
            return View(new BookingCreateViewModel { FacilityId = facilityId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Book(BookingCreateViewModel model)
        {
            ModelState.Remove(nameof(model.UserId)); // set from the signed-in student, not the form
            if (!ModelState.IsValid)
            {
                ViewBag.Facility = await _facilities.GetAsync(model.FacilityId);
                return View(model);
            }
            try
            {
                var booking = await _bookings.CreateBookingAsync(
                    model.FacilityId, CurrentUserId, model.BookingDate, model.StartTime, model.EndTime, model.Purpose);
                TempData["Success"] = "Your booking request was submitted and is pending approval.";
                return RedirectToAction(nameof(MyBookings));
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                ViewBag.Facility = await _facilities.GetAsync(model.FacilityId);
                return View(model);
            }
        }

        public async Task<IActionResult> MyBookings() =>
            View(await _bookings.ListBookingsForUserAsync(CurrentUserId));

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelBooking(int id)
        {
            var booking = await _bookings.GetBookingAsync(id);
            if (booking == null || booking.UserId != CurrentUserId) return Forbid();
            await _bookings.CancelAsync(id);
            TempData["Success"] = "Booking cancelled.";
            return RedirectToAction(nameof(MyBookings));
        }

        public async Task<IActionResult> Profile() => View(await _users.GetAsync(CurrentUserId));

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Please check your new password (min 6 characters, and it must match).";
                return RedirectToAction(nameof(Profile));
            }
            await _studentAuth.SetPasswordAsync(CurrentUserId, model.NewPassword);
            TempData["Success"] = "Password updated.";
            return RedirectToAction(nameof(Profile));
        }

        // Webcam-captured (or uploaded) profile photo - the browser's
        // getUserMedia + <canvas> takes the still and posts it here as a
        // regular file, matching the "Webcam integration" additional feature.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadProfilePicture(IFormFile photo)
        {
            if (photo == null || photo.Length == 0)
            {
                TempData["Error"] = "No photo received.";
                return RedirectToAction(nameof(Profile));
            }
            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "profiles");
            Directory.CreateDirectory(uploadsDir);
            var fileName = $"user_{CurrentUserId}_{DateTime.Now.Ticks}.jpg";
            var fullPath = Path.Combine(uploadsDir, fileName);
            using (var stream = new FileStream(fullPath, FileMode.Create))
                await photo.CopyToAsync(stream);

            var user = await _users.GetAsync(CurrentUserId);
            user.ProfilePicturePath = $"/uploads/profiles/{fileName}";
            await _users.UpdateAsync(user);

            TempData["Success"] = "Profile picture updated.";
            return RedirectToAction(nameof(Profile));
        }
    }
}
