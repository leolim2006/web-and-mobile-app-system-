using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Data;
using SportFacilityHub.Models;
using Microsoft.EntityFrameworkCore;

namespace SportFacilityHub.Controllers
{
    /// <summary>
    /// Handles the "Feedback" link in the footer - reachable from every
    /// page (including pre-login), so this stays anonymous-friendly rather
    /// than requiring either auth scheme.
    /// </summary>
    [AllowAnonymous]
    public class FeedbackController : Controller
    {
        private const int MaxImages = 5;
        private const int MaxWords = 500;

        private readonly ApplicationDbContext _db;
        private readonly IWebHostEnvironment _env;

        public FeedbackController(ApplicationDbContext db, IWebHostEnvironment env)
        {
            _db = db;
            _env = env;
        }

        [HttpPost]
        public async Task<IActionResult> Submit(string title, string message, List<IFormFile> images, string returnUrl)
        {
            // Admins manage feedback, they don't submit it - blocked here
            // too (not just hidden in the UI) in case someone posts
            // directly to this endpoint while signed in as admin.
            if (User.Identity?.IsAuthenticated == true && User.IsInRole("Admin"))
            {
                TempData["Error"] = "Admin accounts can't submit feedback.";
                return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                    ? LocalRedirect(returnUrl)
                    : RedirectToAction("Index", "Home");
            }

            var wordCount = (message ?? "").Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;

            if (string.IsNullOrWhiteSpace(title))
                TempData["Error"] = "Please enter a title.";
            else if (string.IsNullOrWhiteSpace(message))
                TempData["Error"] = "Please write some feedback before submitting.";
            else if (wordCount > MaxWords)
                TempData["Error"] = $"That's {wordCount} words - please keep feedback under {MaxWords} words.";
            else if (images != null && images.Count > MaxImages)
                TempData["Error"] = $"You can attach up to {MaxImages} photos - you selected {images.Count}.";
            else
            {
                var feedback = new Feedback { Title = title.Trim(), Message = message.Trim() };

                // Anyone signed in (member OR staff/admin) gets attributed;
                // a visitor on the pre-login pages stays anonymous - the
                // footer link works everywhere, so this can't assume a
                // logged-in identity under either scheme.
                var memberAuth = await HttpContext.AuthenticateAsync(MemberAccountController.SchemeName);
                var claim = (memberAuth?.Succeeded == true ? memberAuth.Principal : User)
                    ?.FindFirst(ClaimTypes.NameIdentifier);
                if (claim != null && int.TryParse(claim.Value, out var userId))
                    feedback.SubmittedByUserId = userId;

                _db.Feedbacks.Add(feedback);
                await _db.SaveChangesAsync();

                if (images != null && images.Count > 0)
                {
                    var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "feedback");
                    Directory.CreateDirectory(uploadsDir);
                    foreach (var image in images.Take(MaxImages))
                    {
                        if (image.Length == 0) continue;
                        var fileName = $"feedback_{feedback.Id}_{Guid.NewGuid():N}{Path.GetExtension(image.FileName)}";
                        var fullPath = Path.Combine(uploadsDir, fileName);
                        using (var stream = new FileStream(fullPath, FileMode.Create))
                            await image.CopyToAsync(stream);
                        _db.FeedbackImages.Add(new FeedbackImage { FeedbackId = feedback.Id, ImagePath = $"/uploads/feedback/{fileName}" });
                    }
                    await _db.SaveChangesAsync();
                }

                TempData["Success"] = "Thanks for your feedback!";
            }

            return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction("Index", "Entry");
        }
    }
}
