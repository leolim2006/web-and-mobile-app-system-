using Microsoft.EntityFrameworkCore;
using SportFacilityHub.Data;
using SportFacilityHub.Models;

namespace SportFacilityHub.Services
{
    public class FacilityUtilization
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public int TotalBookings { get; set; }
        public int Approved { get; set; }
        public int Cancelled { get; set; }
    }

    public interface IFacilityService
    {
        Task<List<Facility>> ListAsync(string category = null);
        Task<Facility> GetAsync(int id);
        Task<Facility> AddAsync(Facility facility);
        Task UpdateAsync(Facility facility);
        Task DeleteAsync(int id);
        Task SetConditionAsync(int facilityId, string condition);
        Task<List<FacilityUtilization>> UtilizationReportAsync();
    }

    /// <summary>Port of FacilityManager from database.py (module d).</summary>
    public class FacilityService : IFacilityService
    {
        private readonly ApplicationDbContext _db;

        public FacilityService(ApplicationDbContext db) => _db = db;

        public Task<List<Facility>> ListAsync(string category = null)
        {
            var query = _db.Facilities.AsQueryable();
            if (!string.IsNullOrEmpty(category) && category != "All")
                query = query.Where(f => f.Category == category);
            return query.OrderBy(f => f.Category).ThenBy(f => f.Name).ToListAsync();
        }

        public Task<Facility> GetAsync(int id) =>
            _db.Facilities.FirstOrDefaultAsync(f => f.Id == id);

        public async Task<Facility> AddAsync(Facility facility)
        {
            facility.Status = "Available";
            _db.Facilities.Add(facility);
            await _db.SaveChangesAsync();
            return facility;
        }

        public async Task UpdateAsync(Facility facility)
        {
            var existing = await _db.Facilities.FindAsync(facility.Id)
                ?? throw new InvalidOperationException("Facility not found.");
            existing.Name = facility.Name;
            existing.Category = facility.Category;
            existing.Type = facility.Type;
            existing.Capacity = facility.Capacity;
            existing.Location = facility.Location;
            existing.Condition = facility.Condition;
            await _db.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var facility = await _db.Facilities.FindAsync(id);
            if (facility != null)
            {
                _db.Facilities.Remove(facility);
                await _db.SaveChangesAsync();
            }
        }

        public async Task SetConditionAsync(int facilityId, string condition)
        {
            var facility = await _db.Facilities.FindAsync(facilityId)
                ?? throw new InvalidOperationException("Facility not found.");
            facility.Condition = condition;
            facility.Status = (condition == "Under Maintenance" || condition == "Out of Service")
                ? "Maintenance" : "Available";
            await _db.SaveChangesAsync();
        }

        public async Task<List<FacilityUtilization>> UtilizationReportAsync()
        {
            return await _db.Facilities
                .Select(f => new FacilityUtilization
                {
                    Id = f.Id,
                    Name = f.Name,
                    Category = f.Category,
                    TotalBookings = f.Bookings.Count,
                    Approved = f.Bookings.Count(b => b.Status == "Approved"),
                    Cancelled = f.Bookings.Count(b => b.Status == "Cancelled")
                })
                .OrderByDescending(r => r.TotalBookings)
                .ToListAsync();
        }
    }
}
