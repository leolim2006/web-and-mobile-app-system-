using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using SportFacilityHub.Services;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// Admin-only reporting dashboard: facility popularity, recent
    /// activity, recent payments, a bookings-by-category pie chart, hot
    /// (most active) members, and recent member feedback - plus turning
    /// all of that into a downloadable or emailable PDF.
    ///
    /// The page, the generated PDF, and the emailed copy all use the same
    /// IStringLocalizer, so whichever language the admin currently has
    /// selected (via the ENG/BM/CN switcher) is what comes out in all
    /// three places - there's no separate "report language" setting.
    /// </summary>
    [Authorize]
    public class ReportController : Controller
    {
        private readonly IReportService _reports;
        private readonly IEmailService _email;
        private readonly IStringLocalizer<SportFacilityHub.SharedResource> _t;

        public ReportController(IReportService reports, IEmailService email, IStringLocalizer<SportFacilityHub.SharedResource> localizer)
        {
            _reports = reports;
            _email = email;
            _t = localizer;
        }

        public async Task<IActionResult> Index()
        {
            var data = await _reports.GetReportDataAsync();
            return View(data);
        }

        // Serves the pie chart as a plain image so the web page and the
        // PDF are guaranteed to show the identical chart - one drawing
        // routine, two destinations.
        [HttpGet]
        public async Task<IActionResult> PieChart()
        {
            var data = await _reports.GetReportDataAsync();
            var bytes = _reports.DrawCategoryPieChart(data.CategoryDistribution);
            return File(bytes, "image/png");
        }

        [HttpGet]
        public async Task<IActionResult> GeneratePdf()
        {
            var data = await _reports.GetReportDataAsync();
            var pdfBytes = _reports.GeneratePdf(data, User.Identity?.Name);
            return File(pdfBytes, "application/pdf", $"SportFacilityHub_Report_{DateTime.Now:yyyyMMdd_HHmm}.pdf");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EmailReport(string toEmail)
        {
            if (string.IsNullOrWhiteSpace(toEmail))
            {
                TempData["Error"] = _t["Enter an email address to send the report to."].Value;
                return RedirectToAction(nameof(Index));
            }

            var data = await _reports.GetReportDataAsync();
            var pdfBytes = _reports.GeneratePdf(data, User.Identity?.Name);
            var fileName = $"SportFacilityHub_Report_{DateTime.Now:yyyyMMdd_HHmm}.pdf";

            var result = await _email.SendWithDetailsAsync(
                toEmail,
                _t["Sport Facility Hub - Admin Report"].Value,
                $"{_t["Attached is the admin report generated on"].Value} {data.GeneratedAt:dd MMM yyyy, h:mm tt}.",
                isHtml: false,
                attachmentBytes: pdfBytes,
                attachmentFileName: fileName);

            TempData[result.Success ? "Success" : "Error"] = result.Success
                ? $"{_t["Report emailed to"].Value} {toEmail}."
                : $"{_t["Couldn't email the report:"].Value} {result.Error}";
            return RedirectToAction(nameof(Index));
        }
    }
}
