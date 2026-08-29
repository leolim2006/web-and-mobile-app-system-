using Microsoft.EntityFrameworkCore;
using SportFacilityHub.Data;
using SportFacilityHub.Models;

namespace SportFacilityHub.Services
{
    public interface IUserService
    {
        Task<List<AppUser>> ListAsync();
        Task<AppUser> GetAsync(int id);
        Task<AppUser> FindByMemberIdAsync(string memberId);
        Task<AppUser> FindByUsernameAsync(string username);
        Task<AppUser> FindByEmailAsync(string email);
        Task<List<AppUser>> SearchAsync(string searchText, string role);
        Task<AppUser> AddAsync(AppUser user);
        Task UpdateAsync(AppUser user);
        Task UpdateContactInfoAsync(int userId, string address, string phoneCountryCode, string phoneNumber);
        Task DeleteAsync(int id);
        Task<string> GenerateNextMemberIdAsync();
        string SuggestUsername(string name);
    }

    /// <summary>Member/Staff/Admin directory - who's who, independent of login credentials.</summary>
    public class UserService : IUserService
    {
        private readonly ApplicationDbContext _db;

        public UserService(ApplicationDbContext db) => _db = db;

        public Task<List<AppUser>> ListAsync() =>
            _db.Users.OrderBy(u => u.Name).ToListAsync();

        public Task<AppUser> GetAsync(int id) =>
            _db.Users.FirstOrDefaultAsync(u => u.Id == id);

        public Task<AppUser> FindByMemberIdAsync(string memberId)
        {
            memberId = (memberId ?? "").Trim().ToUpperInvariant();
            return _db.Users.FirstOrDefaultAsync(u => u.MemberId == memberId);
        }

        public Task<AppUser> FindByUsernameAsync(string username)
        {
            username = (username ?? "").Trim();
            return _db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == username.ToLower());
        }

        public Task<AppUser> FindByEmailAsync(string email)
        {
            email = (email ?? "").Trim();
            return _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower());
        }

        public Task<List<AppUser>> SearchAsync(string searchText, string role)
        {
            var query = _db.Users.AsQueryable();
            if (!string.IsNullOrEmpty(role) && role != "All")
                query = query.Where(u => u.Role == role);
            if (!string.IsNullOrEmpty(searchText))
                query = query.Where(u => u.Name.Contains(searchText)
                                       || u.MemberId.Contains(searchText)
                                       || u.Username.Contains(searchText)
                                       || u.Email.Contains(searchText));
            return query.OrderBy(u => u.Name).ToListAsync();
        }

        // Next sequential M-0001, M-0002, ... membership number.
        public async Task<string> GenerateNextMemberIdAsync()
        {
            var maxNumber = 0;
            var ids = await _db.Users.Select(u => u.MemberId).ToListAsync();
            foreach (var id in ids)
            {
                var digits = (id ?? "").Replace("M-", "");
                if (int.TryParse(digits, out var n) && n > maxNumber) maxNumber = n;
            }
            return $"M-{(maxNumber + 1):D4}";
        }

        public string SuggestUsername(string name)
        {
            var slug = new string((name ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
            return string.IsNullOrEmpty(slug) ? "" : slug;
        }

        private async Task AssertUniqueMemberIdAsync(string memberId, int? ignoreUserId)
        {
            var existing = await FindByMemberIdAsync(memberId);
            if (existing != null && existing.Id != ignoreUserId)
                throw new InvalidOperationException(
                    $"Membership ID '{memberId}' is already assigned to {existing.Name}.");
        }

        private async Task AssertUniqueUsernameAsync(string username, int? ignoreUserId)
        {
            var existing = await FindByUsernameAsync(username);
            if (existing != null && existing.Id != ignoreUserId)
                throw new InvalidOperationException(
                    $"Username '{username}' is already taken.");
        }

        public async Task<AppUser> AddAsync(AppUser user)
        {
            user.MemberId = (user.MemberId ?? "").Trim().ToUpperInvariant();
            user.Username = (user.Username ?? "").Trim();
            await AssertUniqueMemberIdAsync(user.MemberId, null);
            await AssertUniqueUsernameAsync(user.Username, null);
            _db.Users.Add(user);
            await _db.SaveChangesAsync();
            return user;
        }

        public async Task UpdateAsync(AppUser user)
        {
            user.MemberId = (user.MemberId ?? "").Trim().ToUpperInvariant();
            user.Username = (user.Username ?? "").Trim();
            await AssertUniqueMemberIdAsync(user.MemberId, user.Id);
            await AssertUniqueUsernameAsync(user.Username, user.Id);

            var existing = await _db.Users.FindAsync(user.Id)
                ?? throw new InvalidOperationException("User not found.");

            existing.Name = user.Name;
            existing.Role = user.Role;
            existing.Email = user.Email;
            existing.MemberId = user.MemberId;
            existing.Username = user.Username;
            existing.ExpiryDate = user.ExpiryDate;
            existing.BarcodeNumber = user.BarcodeNumber;
            existing.Address = user.Address;
            existing.PhoneCountryCode = user.PhoneCountryCode;
            existing.PhoneNumber = user.PhoneNumber;
            // Deliberately NOT copying PortalPasswordHash/Salt, IsEmailVerified,
            // or ProfilePicturePath here - those are owned by MemberAuthService /
            // the profile-picture upload flow, not the admin edit form, so a
            // plain "edit member details" save can never accidentally wipe them.
            await _db.SaveChangesAsync();
        }

        // Deliberately separate from UpdateAsync (which expects a FULL
        // AppUser and overwrites Name/Role/Email/etc. from it) - this is
        // what the member's own Profile "edit contact info" form posts to,
        // and it must only ever touch these three fields, never anything
        // else on the account.
        public async Task UpdateContactInfoAsync(int userId, string address, string phoneCountryCode, string phoneNumber)
        {
            var user = await _db.Users.FindAsync(userId)
                ?? throw new InvalidOperationException("User not found.");
            user.Address = (address ?? "").Trim();
            user.PhoneCountryCode = (phoneCountryCode ?? "").Trim();
            user.PhoneNumber = (phoneNumber ?? "").Trim();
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
