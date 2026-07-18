using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Models;
using SportFacilityHub.Services;

namespace SportFacilityHub.Controllers
{
    /// <summary>Card-holder (Student/Faculty/Staff/Admin) management.</summary>
    [Authorize]
    public class UsersController : Controller
    {
        private readonly IUserService _users;

        public UsersController(IUserService users) => _users = users;

        public async Task<IActionResult> Index(string q, string role)
        {
            ViewBag.Query = q;
            ViewBag.Role = role ?? "All";
            return View(await _users.SearchAsync(q, role));
        }

        public async Task<IActionResult> Details(int id)
        {
            var user = await _users.GetAsync(id);
            if (user == null) return NotFound();
            return View(user);
        }

        public IActionResult Create() => View(new AppUser { ExpiryDate = DateTime.Today.AddYears(3) });

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AppUser user)
        {
            if (!ModelState.IsValid) return View(user);
            try
            {
                await _users.AddAsync(user);
                TempData["Success"] = $"{user.Name} was added.";
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(user);
            }
        }

        public async Task<IActionResult> Edit(int id)
        {
            var user = await _users.GetAsync(id);
            if (user == null) return NotFound();
            return View(user);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, AppUser user)
        {
            if (id != user.Id) return NotFound();
            if (!ModelState.IsValid) return View(user);
            try
            {
                await _users.UpdateAsync(user);
                TempData["Success"] = $"{user.Name} was updated.";
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(user);
            }
        }

        public async Task<IActionResult> Delete(int id)
        {
            var user = await _users.GetAsync(id);
            if (user == null) return NotFound();
            return View(user);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            await _users.DeleteAsync(id);
            TempData["Success"] = "User deleted.";
            return RedirectToAction(nameof(Index));
        }

        // AJAX helper for the "scan-like" quick-add form: given a student ID,
        // suggest the institutional email address the way the desktop app's
        // card scanner auto-filled it.
        [HttpGet]
        public IActionResult SuggestEmail(string studentId) =>
            Json(new { email = _users.SuggestEmail(studentId) });
    }
}
