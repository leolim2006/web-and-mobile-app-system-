using Microsoft.EntityFrameworkCore;
using SportFacilityHub.Data;
using SportFacilityHub.Models;

namespace SportFacilityHub.Services
{
    public interface IMaintenanceService
    {
        Task<MaintenanceLog> LogIssueAsync(int facilityId, string description, string reportedBy, DateTime? logDate = null);
        Task UpdateStatusAsync(int logId, string status);
        Task<List<MaintenanceLog>> ListLogsAsync(int? facilityId = null, string status = null);
    }

    /// <summary>Port of MaintenanceManager from database.py (module e).</summary>
    public class MaintenanceService : IMaintenanceService
    {
        private readonly ApplicationDbContext _db;
        private readonly IFacilityService _facilityService;

        public MaintenanceService(ApplicationDbContext db, IFacilityService facilityService)
        {
            _db = db;
            _facilityService = facilityService;
        }

        public async Task<MaintenanceLog> LogIssueAsync(int facilityId, string description, string reportedBy, DateTime? logDate = null)
        {
            description = (description ?? "").Trim();
            reportedBy = (reportedBy ?? "").Trim();
            if (facilityId == 0 || string.IsNullOrEmpty(description) || string.IsNullOrEmpty(reportedBy))
                throw new InvalidOperationException("Facility, description, and reporter are required.");

            var log = new MaintenanceLog
            {
                FacilityId = facilityId,
                LogDate = logDate ?? DateTime.Today,
                Description = description,
                Status = "Reported",
                ReportedBy = reportedBy
            };
            _db.MaintenanceLogs.Add(log);
            await _db.SaveChangesAsync();

            // Automatically flag the facility as under maintenance, same as the desktop app.
            await _facilityService.SetConditionAsync(facilityId, "Under Maintenance");
            return log;
        }

        public async Task UpdateStatusAsync(int logId, string status)
        {
            var log = await _db.MaintenanceLogs.FindAsync(logId)
                ?? throw new InvalidOperationException("Maintenance log not found.");
            log.Status = status;
            await _db.SaveChangesAsync();
            if (status == "Resolved")
                await _facilityService.SetConditionAsync(log.FacilityId, "Good");
        }

        public Task<List<MaintenanceLog>> ListLogsAsync(int? facilityId = null, string status = null)
        {
            var query = _db.MaintenanceLogs.Include(m => m.Facility).AsQueryable();
            if (facilityId.HasValue)
                query = query.Where(m => m.FacilityId == facilityId.Value);
            if (!string.IsNullOrEmpty(status) && status != "All")
                query = query.Where(m => m.Status == status);
            return query.OrderByDescending(m => m.LogDate).ToListAsync();
        }
    }
}
