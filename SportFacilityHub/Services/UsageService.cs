using Microsoft.EntityFrameworkCore;
using SportFacilityHub.Data;
using SportFacilityHub.Models;

namespace SportFacilityHub.Services
{
    public interface IUsageService
    {
        Task<UsageLog> CheckInAsync(int facilityId, int? bookingId, string notes = "");
        Task CheckOutAsync(int usageLogId);
        Task<List<UsageLog>> ListLogsAsync(int? facilityId = null);
    }

    /// <summary>Port of UsageManager from database.py (module e).</summary>
    public class UsageService : IUsageService
    {
        private readonly ApplicationDbContext _db;

        public UsageService(ApplicationDbContext db) => _db = db;

        public async Task<UsageLog> CheckInAsync(int facilityId, int? bookingId, string notes = "")
        {
            var log = new UsageLog
            {
                FacilityId = facilityId,
                BookingId = bookingId,
                CheckIn = DateTime.Now,
                Notes = notes
            };
            _db.UsageLogs.Add(log);
            await _db.SaveChangesAsync();
            return log;
        }

        public async Task CheckOutAsync(int usageLogId)
        {
            var log = await _db.UsageLogs.FindAsync(usageLogId)
                ?? throw new InvalidOperationException("Usage log not found.");
            log.CheckOut = DateTime.Now;
            await _db.SaveChangesAsync();
        }

        public Task<List<UsageLog>> ListLogsAsync(int? facilityId = null)
        {
            var query = _db.UsageLogs.Include(u => u.Facility).AsQueryable();
            if (facilityId.HasValue)
                query = query.Where(u => u.FacilityId == facilityId.Value);
            return query.OrderByDescending(u => u.CheckIn).ToListAsync();
        }
    }
}
