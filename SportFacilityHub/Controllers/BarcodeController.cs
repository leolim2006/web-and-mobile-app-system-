using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// Serves the rendered barcode image for a user's barcode number -
    /// the web equivalent of calling barcode_gen.get_barcode_image(number)
    /// and displaying the resulting PNG.
    /// </summary>
    [Authorize]
    public class BarcodeController : Controller
    {
        private readonly IBarcodeGenerator _generator;

        public BarcodeController(IBarcodeGenerator generator) => _generator = generator;

        [HttpGet]
        [AllowAnonymous] // an <img src="..."> tag can't carry a cookie header for cross-context use; the barcode number itself isn't sensitive
        public IActionResult ForNumber(string number)
        {
            var bytes = _generator.GetBarcodeImage(number);
            if (bytes == null) return NotFound();
            return File(bytes, "image/png");
        }

        [HttpGet]
        [AllowAnonymous] // scanned by a phone camera, which carries no session cookie
        public IActionResult ForContent(string content)
        {
            var bytes = _generator.GetQrImage(content);
            if (bytes == null) return NotFound();
            return File(bytes, "image/png");
        }
    }
}
