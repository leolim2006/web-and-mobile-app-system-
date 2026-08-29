using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;
using SportFacilityHub.ViewModels;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// The member self-service portal's login gate - separate from the
    /// staff/admin AccountController, with its own cookie scheme
    /// ("MemberScheme") so a member session and a staff session can never
    /// be confused with one another. Covers sign in, self-registration with
    /// email OTP confirmation, and forgot/reset password (also by OTP).
    /// </summary>
    public class MemberAccountController : Controller
    {
        public const string SchemeName = "MemberScheme";
        private readonly IMemberAuthService _memberAuth;
        private readonly IUserService _users;
        private readonly IFacilityService _facilities;

        public MemberAccountController(IMemberAuthService memberAuth, IUserService users, IFacilityService facilities)
        {
            _memberAuth = memberAuth;
            _users = users;
            _facilities = facilities;
        }

        // ---- sign in --------------------------------------------------------------
        [HttpGet]
        public async Task<IActionResult> Login(string returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Dashboard", "Member");
            ViewBag.ReturnUrl = returnUrl;
            ViewBag.Facilities = await _facilities.ListAsync();
            return View(new MemberLoginViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(MemberLoginViewModel model, string returnUrl = null)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Facilities = await _facilities.ListAsync();
                return View(model);
            }

            var user = await _memberAuth.VerifyLoginAsync(model.Username, model.Password);
            if (user == null)
            {
                // Distinguish "right password, email just never got confirmed"
                // from a flat invalid-credentials message, so people aren't
                // stuck guessing why a correct password won't work.
                var existing = await _users.FindByUsernameAsync(model.Username);
                if (existing != null && existing.HasPortalPassword && !existing.IsEmailVerified)
                {
                    TempData["Error"] = "Please confirm your email before signing in.";
                    return RedirectToAction(nameof(ConfirmEmail), new { username = model.Username });
                }
                ModelState.AddModelError("", "Invalid username or password.");
                ViewBag.Facilities = await _facilities.ListAsync();
                return View(model);
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, user.Name),
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new("MemberId", user.MemberId),
                new("Avatar", user.ProfilePicturePath ?? "")
            };
            var identity = new ClaimsIdentity(claims, SchemeName);
            await HttpContext.SignInAsync(SchemeName, new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true });

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return RedirectToAction("Dashboard", "Member");
        }

        [Authorize(AuthenticationSchemes = SchemeName)]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(SchemeName);
            return RedirectToAction("Login");
        }

        // ---- self-registration ------------------------------------------------------
        [HttpGet]
        public async Task<IActionResult> Register()
        {
            ViewBag.Facilities = await _facilities.ListAsync();
            return View(new MemberRegisterViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(MemberRegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Facilities = await _facilities.ListAsync();
                return View(model);
            }

            var result = await _memberAuth.RegisterAsync(model.Name, model.Email, model.Username, model.Password);
            if (!result.Success)
            {
                ModelState.AddModelError("", result.Error);
                ViewBag.Facilities = await _facilities.ListAsync();
                return View(model);
            }

            TempData["Success"] = result.EmailSent
                ? $"Almost there! Your membership ID is {result.User.MemberId}. We've emailed a confirmation code to {model.Email}."
                : $"Your membership ID is {result.User.MemberId}. We couldn't send the confirmation email right now - use the code below.";
            if (result.DevCode != null)
                TempData["DevCode"] = result.DevCode;

            return RedirectToAction(nameof(ConfirmEmail), new { username = model.Username });
        }

        // ---- email confirmation ------------------------------------------------------
        [HttpGet]
        public async Task<IActionResult> ConfirmEmail(string username)
        {
            var existing = await _users.FindByUsernameAsync(username);
            return View(new ConfirmEmailViewModel
            {
                Username = username,
                NeedsPassword = existing != null && !existing.HasPortalPassword
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmEmail(ConfirmEmailViewModel model)
        {
            if (model.NeedsPassword)
            {
                if (string.IsNullOrEmpty(model.Password) || !PasswordPolicy.IsValid(model.Password))
                    ModelState.AddModelError(nameof(model.Password), PasswordPolicy.RequirementMessage);
                else if (model.Password != model.ConfirmPassword)
                    ModelState.AddModelError(nameof(model.ConfirmPassword), "Passwords do not match.");
            }
            if (!ModelState.IsValid) return View(model);

            var result = await _memberAuth.ConfirmEmailAsync(model.Username, model.Code, model.Password);
            if (!result.Success)
            {
                ModelState.AddModelError("", result.Error);
                return View(model);
            }

            TempData["Success"] = "Email confirmed! You can now sign in.";
            return RedirectToAction(nameof(Login));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendCode(string username, string purpose)
        {
            var result = await _memberAuth.ResendCodeAsync(username, purpose);
            TempData["Success"] = result.EmailSent
                ? "A new code has been emailed to you."
                : "We couldn't send the email right now - use the code below.";
            if (result.DevCode != null)
                TempData["DevCode"] = result.DevCode;

            return purpose == "PasswordReset"
                ? RedirectToAction(nameof(ResetPassword), new { username })
                : RedirectToAction(nameof(ConfirmEmail), new { username });
        }

        // ---- forgot / reset password --------------------------------------------------
        [HttpGet]
        public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var result = await _memberAuth.ForgotPasswordAsync(model.UsernameOrEmail);
            // Always proceed to the reset screen with a generic message,
            // regardless of whether an account was actually found.
            TempData["Success"] = "If that account exists, a reset code has been emailed to it.";
            if (result.DevCode != null)
                TempData["DevCode"] = result.DevCode;

            var usernameForNextStep = result.User?.Username ?? model.UsernameOrEmail;
            return RedirectToAction(nameof(ResetPassword), new { username = usernameForNextStep });
        }

        [HttpGet]
        public IActionResult ResetPassword(string username) =>
            View(new ResetPasswordViewModel { Username = username });

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var result = await _memberAuth.ResetPasswordAsync(model.Username, model.Code, model.NewPassword);
            if (!result.Success)
            {
                ModelState.AddModelError("", result.Error);
                return View(model);
            }

            TempData["Success"] = "Password reset. You can now sign in with your new password.";
            return RedirectToAction(nameof(Login));
        }
    }
}
