using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;
using SportFacilityHub.ViewModels;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// The member-facing self-service portal: browse facilities, make and
    /// manage their own bookings, and edit their profile (password, profile
    /// picture).
    /// </summary>
    [Authorize(AuthenticationSchemes = MemberAccountController.SchemeName)]
    public class MemberController : Controller
    {
        private readonly IFacilityService _facilities;
        private readonly IBookingService _bookings;
        private readonly IUserService _users;
        private readonly IMemberAuthService _memberAuth;
        private readonly IPaymentService _payments;
        private readonly IWebHostEnvironment _env;

        public MemberController(IFacilityService facilities, IBookingService bookings,
            IUserService users, IMemberAuthService memberAuth, IPaymentService payments, IWebHostEnvironment env)
        {
            _facilities = facilities;
            _bookings = bookings;
            _users = users;
            _memberAuth = memberAuth;
            _payments = payments;
            _env = env;
        }

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        public async Task<IActionResult> Dashboard()
        {
            var myBookings = await _bookings.ListBookingsForUserAsync(CurrentUserId);
            ViewBag.Upcoming = myBookings.Where(b => b.Status == "Approved" && b.BookingDate >= DateTime.Today)
                                         .OrderBy(b => b.BookingDate).Take(5).ToList();
            ViewBag.PendingCount = myBookings.Count(b => b.Status == "Pending");
            ViewBag.HasActiveMembership = await _payments.HasActiveMembershipAsync(CurrentUserId);
            return View(myBookings);
        }

        public async Task<IActionResult> Browse(string category)
        {
            ViewBag.Category = category ?? "All";
            ViewBag.HasActiveMembership = await _payments.HasActiveMembershipAsync(CurrentUserId);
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
            // "Unpaid members can still see facilities but cannot book" -
            // caught here before they even reach the booking form, and
            // again inside BookingService.CreateBookingAsync as a
            // belt-and-braces check (e.g. against a direct POST).
            if (!await _payments.HasActiveMembershipAsync(CurrentUserId))
            {
                TempData["Error"] = $"Please pay your monthly membership fee (RM{PaymentService.MonthlyFee:0.00}) before booking.";
                return RedirectToAction("Index", "Billing");
            }

            var facility = await _facilities.GetAsync(facilityId);
            if (facility == null) return NotFound();
            ViewBag.Facility = facility;
            return View(new BookingCreateViewModel { FacilityId = facilityId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Book(BookingCreateViewModel model)
        {
            ModelState.Remove(nameof(model.UserId)); // set from the signed-in member, not the form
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
        public async Task<IActionResult> UpdateContactInfo(MemberContactInfoViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Please check the address/phone fields - " +
                    string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                return RedirectToAction(nameof(Profile));
            }

            await _users.UpdateContactInfoAsync(CurrentUserId, model.Address, model.PhoneCountryCode, model.PhoneNumber);
            TempData["Success"] = "Contact info updated.";
            return RedirectToAction(nameof(Profile));
        }

        // Step 1: member clicks "Change Password" on their profile - this
        // emails them a confirmation code rather than changing anything yet.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestPasswordChange()
        {
            var result = await _memberAuth.RequestPasswordChangeAsync(CurrentUserId);
            TempData["Success"] = result.EmailSent
                ? "A confirmation code has been emailed to you."
                : "We couldn't send the email right now - use the code below.";
            if (result.DevCode != null)
                TempData["DevCode"] = result.DevCode;
            return RedirectToAction(nameof(ChangePasswordConfirm));
        }

        // Step 2: enter the code + new password.
        [HttpGet]
        public IActionResult ChangePasswordConfirm() => View(new ChangePasswordConfirmViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePasswordConfirm(ChangePasswordConfirmViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var result = await _memberAuth.ConfirmPasswordChangeAsync(CurrentUserId, model.Code, model.NewPassword);
            if (!result.Success)
            {
                ModelState.AddModelError("", result.Error);
                return View(model);
            }

            TempData["Success"] = "Password updated.";
            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendPasswordChangeCode()
        {
            var result = await _memberAuth.RequestPasswordChangeAsync(CurrentUserId);
            TempData["Success"] = result.EmailSent
                ? "A new code has been emailed to you."
                : "We couldn't send the email right now - use the code below.";
            if (result.DevCode != null)
                TempData["DevCode"] = result.DevCode;
            return RedirectToAction(nameof(ChangePasswordConfirm));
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
