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
    /// Manual cookie-based authentication for the staff/admin management
    /// side of the app (per the brief's requirement to NOT use the
    /// ASP.NET Core Identity framework). Equivalent to AuthManager +
    /// the sign-in screen in the python desktop app.
    /// </summary>
    public class AccountController : Controller
    {
        private readonly IAuthService _authService;
        private readonly IFacilityService _facilities;

        public AccountController(IAuthService authService, IFacilityService facilities)
        {
            _authService = authService;
            _facilities = facilities;
        }

        [HttpGet]
        public async Task<IActionResult> Login(string returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");
            ViewBag.ReturnUrl = returnUrl;
            ViewBag.Facilities = await _facilities.ListAsync();
            return View(new LoginViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string returnUrl = null)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Facilities = await _facilities.ListAsync();
                return View(model);
            }

            var admin = await _authService.VerifyLoginAsync(model.Username, model.Password);
            if (admin == null)
            {
                ModelState.AddModelError("", "Invalid username or password.");
                ViewBag.Facilities = await _facilities.ListAsync();
                return View(model);
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, admin.Username),
                new(ClaimTypes.Role, admin.Role),
                new("AdminId", admin.Id.ToString()),
                new("AdminCode", admin.AdminId ?? ""),
                new("Avatar", admin.ProfilePicturePath ?? "")
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true });

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);
            return RedirectToAction("Index", "Home");
        }

        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }

        [HttpGet]
        public IActionResult AccessDenied() => View();
    }
}
