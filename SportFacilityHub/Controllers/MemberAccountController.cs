using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Models;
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
    ///
    /// Registration, email confirmation, and password reset all end by
    /// signing the member straight in and landing on their Dashboard -
    /// nobody has to re-type credentials right after proving who they are.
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

        private async Task SignInMemberAsync(AppUser user)
        {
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

            await SignInMemberAsync(user);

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

            var result = await _memberAuth.RegisterAsync(model.Name, model.Email, model.Username, model.Password, model.PhoneCountryCode, model.PhoneNumber);
            if (!result.Success)
            {
                ModelState.AddModelError("", result.Error);
                ViewBag.Facilities = await _facilities.ListAsync();
                return View(model);
            }

            TempData["Success"] = result.ResumedExisting
                ? $"Welcome back! Your membership ID is {result.User.MemberId}. We've re-sent your confirmation link to {result.User.Email}."
                : result.EmailSent
                    ? $"Almost there! Your membership ID is {result.User.MemberId}. We've emailed a confirmation link to {model.Email} - just click the button in that email."
                    : $"Your membership ID is {result.User.MemberId}. We couldn't send the confirmation email right now - use the code below.";
            if (result.DevCode != null)
                TempData["DevCode"] = result.DevCode;

            return RedirectToAction(nameof(ConfirmEmail), new { username = result.User.Username });
        }

        // ---- email confirmation ------------------------------------------------------
        // Reached either by manually typing a code, or by clicking the
        // button in the confirmation email (which carries ?code= in the
        // link) - in the latter case this pre-validates the code
        // immediately so the page can show a ✅ next to it before the
        // person does anything else, and if the account already has a
        // password (self-registration), confirms and signs them straight
        // in with no extra click at all.
        [HttpGet]
        public async Task<IActionResult> ConfirmEmail(string username, string code = null)
        {
            var existing = await _users.FindByUsernameAsync(username);
            var needsPassword = existing != null && !existing.HasPortalPassword;

            var model = new ConfirmEmailViewModel { Username = username, NeedsPassword = needsPassword, Code = code };

            if (!string.IsNullOrEmpty(code))
            {
                var isValid = await _memberAuth.ValidateOtpAsync(username, code, "Registration");
                ViewBag.CodePreValidated = isValid;

                // Already has a password and the link is valid - nothing
                // left to ask for, so confirm and sign in immediately.
                if (isValid && !needsPassword)
                {
                    var result = await _memberAuth.ConfirmEmailAsync(username, code);
                    if (result.Success)
                    {
                        await SignInMemberAsync(result.User);
                        TempData["Success"] = "Email confirmed - welcome!";
                        return RedirectToAction("Dashboard", "Member");
                    }
                }
            }

            return View(model);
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

            await SignInMemberAsync(result.User);
            TempData["Success"] = "Email confirmed - welcome!";
            return RedirectToAction("Dashboard", "Member");
        }

        // Polled every few seconds by ConfirmEmail.cshtml while it's showing
        // the waiting screen - if the person clicked the confirmation link
        // somewhere else (another tab, their phone's email app, etc.)
        // instead of typing the code into THIS page, this notices the
        // account is now verified and signs THIS browser in too, so the
        // waiting tab can move itself straight to the Dashboard without
        // the person ever having to come back and type anything here.
        [HttpGet]
        public async Task<IActionResult> CheckEmailVerified(string username)
        {
            var user = await _users.FindByUsernameAsync(username);
            if (user == null || !user.IsEmailVerified)
                return Json(new { verified = false });

            // This action has no [Authorize], so the ambient User here
            // reflects the default (admin) scheme, not MemberScheme -
            // explicitly check whether THIS browser already has a member
            // session before deciding whether to sign one in.
            var memberAuth = await HttpContext.AuthenticateAsync(SchemeName);
            if (memberAuth?.Succeeded != true)
                await SignInMemberAsync(user);
            return Json(new { verified = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendCode(string username, string purpose)
        {
            var result = await _memberAuth.ResendCodeAsync(username, purpose);
            TempData["Success"] = result.EmailSent
                ? "A new confirmation link has been emailed to you."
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

            // The person asked for this to be explicit rather than the usual
            // "if that account exists..." vagueness - tell them plainly so
            // they know to register instead of waiting on an email/code
            // that's never coming.
            if (result.User == null)
            {
                ModelState.AddModelError(string.Empty, "That account doesn't exist. Please create a new account instead.");
                return View(model);
            }

            TempData["Success"] = "A reset link has been emailed to your account.";
            if (result.DevCode != null)
                TempData["DevCode"] = result.DevCode;

            return RedirectToAction(nameof(ResetPassword), new { username = result.User.Username });
        }

        // Reached either manually or by clicking "Reset My Password" in the
        // email (which carries ?code= in the link) - pre-validates the code
        // the moment the page loads so the ✅ shows up immediately and the
        // person can go straight to typing their new password.
        [HttpGet]
        public async Task<IActionResult> ResetPassword(string username, string code = null)
        {
            ViewBag.CodePreValidated = !string.IsNullOrEmpty(code)
                && await _memberAuth.ValidateOtpAsync(username, code, "PasswordReset");
            return View(new ResetPasswordViewModel { Username = username, Code = code });
        }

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

            await SignInMemberAsync(result.User);
            TempData["Success"] = "Password reset - welcome back!";
            return RedirectToAction("Dashboard", "Member");
        }
    }
}
