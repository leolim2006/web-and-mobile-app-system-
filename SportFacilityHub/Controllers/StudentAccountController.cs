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
    /// Separate login gate for the student self-service portal, kept apart
    /// from the staff/admin AccountController the same way the desktop
    /// app's StudentAuthManager was kept separate from AuthManager. Uses its
    /// own cookie scheme ("StudentScheme") so a student session and a staff
    /// session can never be confused with one another.
    /// </summary>
    public class StudentAccountController : Controller
    {
        public const string SchemeName = "StudentScheme";
        private readonly IStudentAuthService _studentAuth;

        public StudentAccountController(IStudentAuthService studentAuth) => _studentAuth = studentAuth;

        [HttpGet]
        public IActionResult Login(string returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Dashboard", "Student");
            ViewBag.ReturnUrl = returnUrl;
            return View(new StudentLoginViewModel());
        }

        // AJAX-friendly helper so the login page can tell a first-time
        // student "set a password" instead of "enter your password".
        [HttpGet]
        public async Task<IActionResult> CheckSetup(string studentId)
        {
            var needsSetup = await _studentAuth.NeedsSetupAsync(studentId);
            return Json(new { needsSetup });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(StudentLoginViewModel model, string returnUrl = null)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _studentAuth.VerifyLoginAsync(model.StudentId, model.Password);
            if (user == null)
            {
                var needsSetup = await _studentAuth.NeedsSetupAsync(model.StudentId);
                ModelState.AddModelError("", needsSetup
                    ? "Choose a password of at least 6 characters to activate your account."
                    : "Invalid Student ID or password.");
                return View(model);
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, user.Name),
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new("StudentId", user.StudentId),
                new("Avatar", user.ProfilePicturePath ?? "")
            };
            var identity = new ClaimsIdentity(claims, SchemeName);
            await HttpContext.SignInAsync(SchemeName, new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true });

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return RedirectToAction("Dashboard", "Student");
        }

        [Authorize(AuthenticationSchemes = SchemeName)]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(SchemeName);
            return RedirectToAction("Login");
        }
    }
}
