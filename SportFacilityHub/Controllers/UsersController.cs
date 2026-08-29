using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Models;
using SportFacilityHub.Services;

namespace SportFacilityHub.Controllers
{
    /// <summary>Member/Staff/Admin directory management.</summary>
    [Authorize]
    public class UsersController : Controller
    {
        private readonly IUserService _users;
        private readonly IMemberAuthService _memberAuth;
        private readonly IPaymentService _payments;

        public UsersController(IUserService users, IMemberAuthService memberAuth, IPaymentService payments)
        {
            _users = users;
            _memberAuth = memberAuth;
            _payments = payments;
        }

        public async Task<IActionResult> Index(string q, string role)
        {
            ViewBag.Query = q;
            ViewBag.Role = role ?? "All";
            return View(await _users.SearchAsync(q, role));
        }

        public async Task<IActionResult> Details(int id)
        {
            var user = await _users.GetAsync(id);
            if (user == null) return NotFound();
            if (user.Role == "Member")
            {
                ViewBag.HasActiveMembership = await _payments.HasActiveMembershipAsync(id);
                ViewBag.PaymentHistory = await _payments.GetHistoryAsync(id);
            }
            return View(user);
        }

        public async Task<IActionResult> Create()
        {
            var user = new AppUser
            {
                ExpiryDate = DateTime.Today.AddYears(1),
                MemberId = await _users.GenerateNextMemberIdAsync()
            };
            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AppUser user, bool sendActivationEmail)
        {
            if (!ModelState.IsValid) return View(user);
            try
            {
                var created = await _users.AddAsync(user);
                var message = $"{user.Name} was added ({user.MemberId}).";

                if (sendActivationEmail)
                {
                    var result = await _memberAuth.SendActivationEmailAsync(created.Id);
                    message += result.EmailSent
                        ? " An activation email was sent so they can set their own password."
                        : " Couldn't send the activation email - you can resend it from their profile.";
                }

                TempData["Success"] = message;
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(user);
            }
        }

        public async Task<IActionResult> Edit(int id)
        {
            var user = await _users.GetAsync(id);
            if (user == null) return NotFound();
            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, AppUser user)
        {
            if (id != user.Id) return NotFound();
            if (!ModelState.IsValid) return View(user);
            try
            {
                await _users.UpdateAsync(user);
                TempData["Success"] = $"{user.Name} was updated.";
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(user);
            }
        }

        public async Task<IActionResult> Delete(int id)
        {
            var user = await _users.GetAsync(id);
            if (user == null) return NotFound();
            return View(user);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            await _users.DeleteAsync(id);
            TempData["Success"] = "User deleted.";
            return RedirectToAction(nameof(Index));
        }

        // "Admin can also help member register": (re)send the same
        // confirmation/activation email a self-registering member gets -
        // works both for a never-activated account and as a staff-assisted
        // password reset for an already-active one.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendActivationEmail(int id)
        {
            var result = await _memberAuth.SendActivationEmailAsync(id);
            TempData[result.EmailSent ? "Success" : "Error"] = result.EmailSent
                ? "Activation/reset email sent."
                : "Couldn't send the email - check the SMTP settings in appsettings.json.";
            if (result.DevCode != null)
                TempData["Success"] += $" (Dev fallback code: {result.DevCode})";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Lets an admin view/print any member's payment receipt from
        // their profile page.
        public async Task<IActionResult> Receipt(int paymentId)
        {
            var payment = await _payments.GetByIdAsync(paymentId);
            if (payment == null) return NotFound();
            return View(payment);
        }

        // AJAX helper for the admin "Add Member" form: suggest a login
        // username from the name they just typed, so the admin doesn't have
        // to invent one from scratch (still fully editable).
        [HttpGet]
        public IActionResult SuggestUsername(string name) =>
            Json(new { username = _users.SuggestUsername(name) });
    }
}
