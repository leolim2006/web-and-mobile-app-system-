using SportFacilityHub.Models;

namespace SportFacilityHub.Services
{
    public interface IStudentAuthService
    {
        Task<AppUser> FindStudentAsync(string studentId);
        Task<bool> NeedsSetupAsync(string studentId);
        Task<AppUser> VerifyLoginAsync(string studentId, string password);
        Task SetPasswordAsync(int userId, string newPassword);
        Task<bool> VerifyPasswordAsync(int userId, string password);
    }

    /// <summary>
    /// Port of StudentAuthManager from database.py. Students sign in with
    /// Student ID + password. Existing student records were created by
    /// staff and never had a password - the FIRST successful sign-in for a
    /// Student ID with no password yet claims the account: whatever
    /// password is entered becomes that student's password from then on.
    /// </summary>
    public class StudentAuthService : IStudentAuthService
    {
        private readonly IUserService _userService;

        public StudentAuthService(IUserService userService) => _userService = userService;

        public async Task<AppUser> FindStudentAsync(string studentId)
        {
            var user = await _userService.FindByStudentIdAsync(studentId);
            return (user != null && user.Role == "Student") ? user : null;
        }

        public async Task<bool> NeedsSetupAsync(string studentId)
        {
            var user = await FindStudentAsync(studentId);
            return user != null && !user.HasPortalPassword;
        }

        public async Task<AppUser> VerifyLoginAsync(string studentId, string password)
        {
            var user = await FindStudentAsync(studentId);
            if (user == null) return null;

            if (!user.HasPortalPassword)
            {
                if ((password ?? "").Trim().Length < 6) return null;
                await SetPasswordAsync(user.Id, password);
                return user;
            }

            return await VerifyPasswordAsync(user.Id, password) ? user : null;
        }

        public async Task SetPasswordAsync(int userId, string newPassword)
        {
            newPassword = (newPassword ?? "").Trim();
            if (newPassword.Length < 6)
                throw new InvalidOperationException("Password must be at least 6 characters.");

            var user = await _userService.GetAsync(userId)
                ?? throw new InvalidOperationException("User not found.");
            user.StudentPasswordSalt = PasswordHasher.GenerateSalt();
            user.StudentPasswordHash = PasswordHasher.Hash(newPassword, user.StudentPasswordSalt);
            await _userService.UpdateAsync(user);
        }

        public async Task<bool> VerifyPasswordAsync(int userId, string password)
        {
            var user = await _userService.GetAsync(userId);
            if (user == null || !user.HasPortalPassword) return false;
            return PasswordHasher.Verify(password, user.StudentPasswordSalt, user.StudentPasswordHash);
        }
    }
}
