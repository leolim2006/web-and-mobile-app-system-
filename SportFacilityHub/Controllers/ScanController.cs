using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// Receives a single captured webcam frame from the browser and runs it
    /// through both recognition passes - the web equivalent of
    /// CameraScanDialog._run_recognition() in id_scanner.py. Detected fields
    /// come back editable (not auto-saved), same as the desktop dialog.
    /// </summary>
    [Authorize]
    public class ScanController : Controller
    {
        private readonly ICardScanService _scanService;

        public ScanController(ICardScanService scanService) => _scanService = scanService;

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(10_000_000)]
        public async Task<IActionResult> IdCard(IFormFile frame)
        {
            if (frame == null || frame.Length == 0)
                return BadRequest(new { error = "No frame received." });

            using var ms = new MemoryStream();
            await frame.CopyToAsync(ms);

            var result = _scanService.Scan(ms.ToArray());

            var foundFields = new List<string>();
            if (!string.IsNullOrEmpty(result.Name)) foundFields.Add("name");
            if (!string.IsNullOrEmpty(result.StudentId)) foundFields.Add("student id");
            if (!string.IsNullOrEmpty(result.ExpiryDate)) foundFields.Add("expiry date");
            if (!string.IsNullOrEmpty(result.BarcodeNumber)) foundFields.Add("barcode number");

            var message = foundFields.Count > 0
                ? $"Filled in: {string.Join(", ", foundFields)}."
                : "Filled in: nothing.";
            if (result.Notes.Count > 0)
                message += " (" + string.Join("; ", result.Notes) + ")";
            if (foundFields.Count == 0)
                message += " Try Scan Again with better lighting/focus, or fill in manually.";

            return Json(new
            {
                name = result.Name,
                studentId = result.StudentId,
                expiryDate = result.ExpiryDate,
                barcodeNumber = result.BarcodeNumber,
                message
            });
        }
    }
}
