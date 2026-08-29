using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// Admin-only utility page: send a test email and see the EXACT reason
    /// it succeeded or failed right on screen, instead of having to dig
    /// through Visual Studio's Output window every time.
    /// </summary>
    [Authorize]
    public class DiagnosticsController : Controller
    {
        private readonly IEmailService _email;
        private readonly IConfiguration _config;

        public DiagnosticsController(IEmailService email, IConfiguration config)
        {
            _email = email;
            _config = config;
        }

        public IActionResult EmailTest()
        {
            var section = _config.GetSection("Smtp");
            ViewBag.Host = section["Host"];
            ViewBag.Port = section["Port"];
            ViewBag.Username = section["Username"];
            ViewBag.HasPassword = !string.IsNullOrWhiteSpace(section["Password"]);
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EmailTest(string toEmail)
        {
            var result = await _email.SendWithDetailsAsync(
                toEmail,
                "Sport Facility Hub - Test Email",
                "If you're reading this, your SMTP settings are working correctly! " +
                "This is a test message sent from the Diagnostics > Test Email page.");

            ViewBag.TestResult = result;
            ViewBag.TestedAddress = toEmail;

            var section = _config.GetSection("Smtp");
            ViewBag.Host = section["Host"];
            ViewBag.Port = section["Port"];
            ViewBag.Username = section["Username"];
            ViewBag.HasPassword = !string.IsNullOrWhiteSpace(section["Password"]);
            return View();
        }
    }
}
