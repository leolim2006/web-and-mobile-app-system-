using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Services;
using SportFacilityHub.ViewModels;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// Member-facing billing: current membership status, payment history,
    /// and two ways to pay the RM120 monthly fee - card, or scan-a-QR-code
    /// (the ConfirmQr action is the C# equivalent of the PHP
    /// order_qr_view.php + cloudflared tunnel flow).
    /// </summary>
    [Authorize(AuthenticationSchemes = MemberAccountController.SchemeName)]
    public class BillingController : Controller
    {
        private readonly IPaymentService _payments;
        private readonly IConfiguration _config;

        public BillingController(IPaymentService payments, IConfiguration config)
        {
            _payments = payments;
            _config = config;
        }

        private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        public async Task<IActionResult> Index()
        {
            ViewBag.HasActiveMembership = await _payments.HasActiveMembershipAsync(CurrentUserId);
            ViewBag.MonthlyFee = PaymentService.MonthlyFee;
            var history = await _payments.GetHistoryAsync(CurrentUserId);
            return View(history);
        }

        // ---- receipt (member's own payments only) --------------------------------------
        public async Task<IActionResult> Receipt(int id)
        {
            var history = await _payments.GetHistoryAsync(CurrentUserId);
            var payment = history.FirstOrDefault(p => p.Id == id);
            if (payment == null) return NotFound();
            return View(payment);
        }

        // ---- card payment -----------------------------------------------------------
        [HttpGet]
        public IActionResult PayCard() => View(new CardPaymentViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PayCard(CardPaymentViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var result = await _payments.PayByCardAsync(CurrentUserId, model.CardNumber, model.ExpiryMonthYear, model.Cvv, model.CardholderName);
            if (!result.Success)
            {
                ModelState.AddModelError("", result.Error);
                return View(model);
            }

            TempData["Success"] = $"Payment of RM{result.Payment.Amount:0.00} received - your membership is active until {result.Payment.PeriodEnd:dd MMM yyyy}.";
            return RedirectToAction(nameof(Receipt), new { id = result.Payment.Id });
        }

        // ---- QR payment (TNG-style scan-to-confirm) ------------------------------------
        [HttpGet]
        public async Task<IActionResult> PayQr()
        {
            var payment = await _payments.CreatePendingQrPaymentAsync(CurrentUserId);

            // The QR must encode a URL a PHONE can reach - not "localhost".
            // Set Payments:PublicBaseUrl in appsettings.json to your
            // cloudflared/ngrok tunnel URL (see README) so a phone on a
            // different network can actually scan and load the confirm
            // page; without it, this falls back to the current request's
            // own host, which only works if that host is already reachable
            // from wherever you're scanning from (e.g. testing on the same
            // machine, or your PC's LAN IP from a phone on the same Wi-Fi).
            var configuredBase = _config["Payments:PublicBaseUrl"];
            var baseUrl = string.IsNullOrWhiteSpace(configuredBase)
                ? $"{Request.Scheme}://{Request.Host}"
                : configuredBase.Trim().TrimEnd('/');

            ViewBag.ConfirmUrl = $"{baseUrl}/Billing/ConfirmQr/{payment.TransactionRef}";
            ViewBag.UsingFallbackUrl = string.IsNullOrWhiteSpace(configuredBase);
            return View(payment);
        }

        // Polled by PayQr.cshtml while the person waits for their phone
        // confirmation to land - avoids them having to manually refresh,
        // and hands back the payment id so the browser can jump straight
        // to the receipt the instant it's paid. Also reports expiry so the
        // waiting screen can stop polling and prompt to generate a new
        // code after 5 minutes of nothing happening.
        [HttpGet]
        public async Task<IActionResult> CheckQrStatus(string transactionRef)
        {
            var payment = await _payments.GetByTransactionRefAsync(transactionRef);
            if (payment == null || payment.UserId != CurrentUserId) return NotFound();
            return Json(new
            {
                paid = payment.Status == "Paid",
                expired = _payments.IsQrExpired(payment),
                paymentId = payment.Id
            });
        }

        // ---- the page a PHONE opens after scanning the QR ------------------------------
        // Deliberately anonymous: the phone scanning the code is not
        // expected to already be signed in to the member portal session
        // running on the original device - same as how a real e-wallet's
        // own app handles the confirmation, not the merchant's website.
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> ConfirmQr(string id)
        {
            var payment = await _payments.GetByTransactionRefAsync(id);
            if (payment == null) return NotFound();
            ViewBag.IsExpired = _payments.IsQrExpired(payment);
            return View(payment);
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmQr(string transactionRef, string phoneNumber)
        {
            var result = await _payments.ConfirmQrPaymentAsync(transactionRef, phoneNumber);
            if (!result.Success)
            {
                TempData["Error"] = result.Error;
                return RedirectToAction(nameof(ConfirmQr), new { id = transactionRef });
            }

            // The phone isn't signed in to the member portal, so it can't
            // use the normal Billing/Receipt action (which checks
            // ownership against the logged-in member) - it gets the same
            // receipt content rendered through its own anonymous view.
            return View("QrReceipt", result.Payment);
        }
    }
}
