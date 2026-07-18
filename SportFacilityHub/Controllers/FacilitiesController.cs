using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportFacilityHub.Models;
using SportFacilityHub.Services;

namespace SportFacilityHub.Controllers
{
    /// <summary>Facility & Resource Management (module d).</summary>
    [Authorize]
    public class FacilitiesController : Controller
    {
        private readonly IFacilityService _facilities;
        private readonly IWebHostEnvironment _env;

        public FacilitiesController(IFacilityService facilities, IWebHostEnvironment env)
        {
            _facilities = facilities;
            _env = env;
        }

        public async Task<IActionResult> Index(string category)
        {
            ViewBag.Category = category ?? "All";
            ViewBag.AllFacilities = await _facilities.ListAsync(); // unfiltered, for the showcase carousel
            return View(await _facilities.ListAsync(category));
        }

        public async Task<IActionResult> Details(int id)
        {
            var facility = await _facilities.GetAsync(id);
            if (facility == null) return NotFound();
            return View(facility);
        }

        public IActionResult Create() => View(new Facility());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Facility facility, IFormFile photo)
        {
            if (!ModelState.IsValid) return View(facility);
            var created = await _facilities.AddAsync(facility);
            if (photo != null && photo.Length > 0)
                await SavePhotoAsync(created, photo);
            TempData["Success"] = $"'{facility.Name}' was added.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int id)
        {
            var facility = await _facilities.GetAsync(id);
            if (facility == null) return NotFound();
            return View(facility);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Facility facility, IFormFile photo)
        {
            if (id != facility.Id) return NotFound();
            if (!ModelState.IsValid) return View(facility);
            try
            {
                await _facilities.UpdateAsync(facility);
                if (photo != null && photo.Length > 0)
                    await SavePhotoAsync(facility, photo);
                TempData["Success"] = $"'{facility.Name}' was updated.";
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
                return View(facility);
            }
        }

        // Direct equivalent of assets.py's save_facility_image(facility_id,
        // source_path) - a real uploaded photo takes over from the
        // procedurally-generated gradient card everywhere the facility is
        // shown (showcase carousel, details page, browse cards).
        private async Task SavePhotoAsync(Facility facility, IFormFile photo)
        {
            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "facilities");
            Directory.CreateDirectory(uploadsDir);
            var fileName = $"facility_{facility.Id}{Path.GetExtension(photo.FileName)}";
            var fullPath = Path.Combine(uploadsDir, fileName);
            using (var stream = new FileStream(fullPath, FileMode.Create))
                await photo.CopyToAsync(stream);

            facility.ImagePath = $"/uploads/facilities/{fileName}";
            await _facilities.UpdateAsync(facility);
        }

        public async Task<IActionResult> Delete(int id)
        {
            var facility = await _facilities.GetAsync(id);
            if (facility == null) return NotFound();
            return View(facility);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            await _facilities.DeleteAsync(id);
            TempData["Success"] = "Facility deleted.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetCondition(int id, string condition)
        {
            await _facilities.SetConditionAsync(id, condition);
            TempData["Success"] = "Condition updated.";
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
