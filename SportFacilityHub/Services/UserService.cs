using Microsoft.EntityFrameworkCore;
using SportFacilityHub.Data;
using SportFacilityHub.Models;

namespace SportFacilityHub.Services
{
    public interface IUserService
    {
        Task<List<AppUser>> ListAsync();
        Task<AppUser> GetAsync(int id);
        Task<AppUser> FindByStudentIdAsync(string studentId);
        Task<List<AppUser>> SearchAsync(string searchText, string role);
        Task<AppUser> AddAsync(AppUser user);
        Task UpdateAsync(AppUser user);
        Task DeleteAsync(int id);
        string SuggestEmail(string studentId, string domain = "tarumt.edu.my");
    }

    /// <summary>Port of UserManager from database.py.</summary>
    public class UserService : IUserService
    {
        private readonly ApplicationDbContext _db;

        public UserService(ApplicationDbContext db) => _db = db;

        public Task<List<AppUser>> ListAsync() =>
            _db.Users.OrderBy(u => u.Name).ToListAsync();

        public Task<AppUser> GetAsync(int id) =>
            _db.Users.FirstOrDefaultAsync(u => u.Id == id);

        public Task<AppUser> FindByStudentIdAsync(string studentId)
        {
            studentId = (studentId ?? "").Trim().ToUpperInvariant();
            return _db.Users.FirstOrDefaultAsync(u => u.StudentId == studentId);
        }

        public Task<List<AppUser>> SearchAsync(string searchText, string role)
        {
            var query = _db.Users.AsQueryable();
            if (!string.IsNullOrEmpty(role) && role != "All")
                query = query.Where(u => u.Role == role);
            if (!string.IsNullOrEmpty(searchText))
                query = query.Where(u => u.Name.Contains(searchText)
                                       || u.StudentId.Contains(searchText)
                                       || u.Email.Contains(searchText));
            return query.OrderBy(u => u.Name).ToListAsync();
        }

        public string SuggestEmail(string studentId, string domain = "tarumt.edu.my")
        {
            studentId = (studentId ?? "").Trim().ToUpperInvariant();
            return string.IsNullOrEmpty(studentId) ? "" : $"{studentId.ToLowerInvariant()}@{domain}";
        }

        private async Task AssertUniqueStudentIdAsync(string studentId, int? ignoreUserId)
        {
            var existing = await FindByStudentIdAsync(studentId);
            if (existing != null && existing.Id != ignoreUserId)
                throw new InvalidOperationException(
                    $"Student ID '{studentId}' is already assigned to {existing.Name}.");
        }

        public async Task<AppUser> AddAsync(AppUser user)
        {
            user.StudentId = (user.StudentId ?? "").Trim().ToUpperInvariant();
            await AssertUniqueStudentIdAsync(user.StudentId, null);
            _db.Users.Add(user);
            await _db.SaveChangesAsync();
            return user;
        }

        public async Task UpdateAsync(AppUser user)
        {
            user.StudentId = (user.StudentId ?? "").Trim().ToUpperInvariant();
            await AssertUniqueStudentIdAsync(user.StudentId, user.Id);

            var existing = await _db.Users.FindAsync(user.Id)
                ?? throw new InvalidOperationException("User not found.");

            existing.Name = user.Name;
            existing.Role = user.Role;
            existing.Email = user.Email;
            existing.StudentId = user.StudentId;
            existing.ExpiryDate = user.ExpiryDate;
            existing.BarcodeNumber = user.BarcodeNumber;
            await _db.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var user = await _db.Users.FindAsync(id);
            if (user != null)
            {
                _db.Users.Remove(user);
                await _db.SaveChangesAsync();
            }
        }
    }
}
