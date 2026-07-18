using Microsoft.EntityFrameworkCore;
using SportFacilityHub.Data;
using SportFacilityHub.Models;

namespace SportFacilityHub.Services
{
    public interface IAuthService
    {
        Task<Admin> VerifyLoginAsync(string username, string password);
        Task ChangePasswordAsync(string username, string newPassword);
        Task<Admin> GetAdminAsync(string username);
    }

    /// <summary>
    /// Port of AuthManager from database.py - the SECURITY module gate for
    /// the staff/admin side of the app. A default admin account is seeded
    /// on first run (see DbInitializer / README credentials).
    /// </summary>
    public class AuthService : IAuthService
    {
        private readonly ApplicationDbContext _db;

        public AuthService(ApplicationDbContext db) => _db = db;

        public async Task<Admin> VerifyLoginAsync(string username, string password)
        {
            var admin = await _db.Admins.FirstOrDefaultAsync(a => a.Username == username);
            if (admin == null) return null;
            return PasswordHasher.Verify(password, admin.Salt, admin.PasswordHash) ? admin : null;
        }

        public async Task ChangePasswordAsync(string username, string newPassword)
        {
            var admin = await _db.Admins.FirstOrDefaultAsync(a => a.Username == username)
                ?? throw new InvalidOperationException("Admin account not found.");
            admin.Salt = PasswordHasher.GenerateSalt();
            admin.PasswordHash = PasswordHasher.Hash(newPassword, admin.Salt);
            await _db.SaveChangesAsync();
        }

        public Task<Admin> GetAdminAsync(string username) =>
            _db.Admins.FirstOrDefaultAsync(a => a.Username == username);
    }
}
