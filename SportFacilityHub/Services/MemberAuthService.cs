using SportFacilityHub.Data;
using SportFacilityHub.Models;
using Microsoft.EntityFrameworkCore;

namespace SportFacilityHub.Services
{
    public class RegistrationResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public AppUser User { get; set; }
        public bool EmailSent { get; set; }
        public string DevCode { get; set; } // only populated when Smtp:DevFallbackShowCode is on and the email failed to send
    }

    public interface IMemberAuthService
    {
        Task<RegistrationResult> RegisterAsync(string name, string email, string username, string password);
        Task<RegistrationResult> ConfirmEmailAsync(string username, string code, string newPassword = null);
        Task<RegistrationResult> ResendCodeAsync(string username, string purpose);
        Task<AppUser> VerifyLoginAsync(string username, string password);
        Task<RegistrationResult> ForgotPasswordAsync(string usernameOrEmail);
        Task<RegistrationResult> ResetPasswordAsync(string username, string code, string newPassword);
        Task SetPasswordAsync(int userId, string newPassword);
        Task<bool> VerifyPasswordAsync(int userId, string password);

        // Self-service, in-session password change - still OTP-gated so
        // that having an active browser session isn't enough on its own to
        // change the password; the member has to also prove control of
        // their email, exactly like a full forgot-password reset would.
        Task<RegistrationResult> RequestPasswordChangeAsync(int userId);
        Task<RegistrationResult> ConfirmPasswordChangeAsync(int userId, string code, string newPassword);

        // Admin-assisted registration: staff creates the member record, then
        // this sends the same confirmation-code email the member would have
        // gotten from self-registering, so they can activate their own login
        // without the admin ever knowing their password.
        Task<RegistrationResult> SendActivationEmailAsync(int userId);
    }

    /// <summary>
    /// Handles the member portal's login lifecycle: self-registration with
    /// email OTP confirmation, sign-in, and forgot/reset/change password -
    /// all by emailed OTP code rather than a clickable link, so it works
    /// the same everywhere with no separate "reset token" page to wire up.
    /// </summary>
    public class MemberAuthService : IMemberAuthService
    {
        private readonly ApplicationDbContext _db;
        private readonly IUserService _userService;
        private readonly IEmailService _emailService;
        private readonly IConfiguration _config;

        private const int OtpLengthDigits = 6;
        private const int OtpValidMinutes = 15;

        public MemberAuthService(ApplicationDbContext db, IUserService userService,
            IEmailService emailService, IConfiguration config)
        {
            _db = db;
            _userService = userService;
            _emailService = emailService;
            _config = config;
        }

        // ---- registration ---------------------------------------------------------
        public async Task<RegistrationResult> RegisterAsync(string name, string email, string username, string password)
        {
            name = (name ?? "").Trim();
            email = (email ?? "").Trim();
            username = (username ?? "").Trim();

            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(username))
                return new RegistrationResult { Success = false, Error = "Name, email, and username are all required." };
            if (!PasswordPolicy.IsValid(password))
                return new RegistrationResult { Success = false, Error = PasswordPolicy.RequirementMessage };
            if (await _userService.FindByUsernameAsync(username) != null)
                return new RegistrationResult { Success = false, Error = $"Username '{username}' is already taken." };
            if (await _userService.FindByEmailAsync(email) != null)
                return new RegistrationResult { Success = false, Error = "An account with that email already exists." };

            var memberId = await _userService.GenerateNextMemberIdAsync();
            var salt = PasswordHasher.GenerateSalt();

            var user = new AppUser
            {
                Name = name,
                Role = "Member",
                Email = email,
                Username = username,
                MemberId = memberId,
                ExpiryDate = DateTime.Today.AddYears(1), // 1-year membership by default
                BarcodeNumber = await NextBarcodeNumberAsync(),
                PortalPasswordSalt = salt,
                PortalPasswordHash = PasswordHasher.Hash(password, salt),
                IsEmailVerified = false
            };
            _db.Users.Add(user);
            await _db.SaveChangesAsync();

            var sendResult = await IssueAndSendOtpAsync(user, "Registration",
                subject: "Confirm your Sport Facility Hub registration",
                bodyIntro: $"Welcome, {user.Name}! Your membership ID is {user.MemberId}.\n\nEnter this code to confirm your registration:");

            return new RegistrationResult
            {
                Success = true,
                User = user,
                EmailSent = sendResult.sent,
                DevCode = sendResult.devCode
            };
        }

        public async Task<RegistrationResult> ConfirmEmailAsync(string username, string code, string newPassword = null)
        {
            var user = await _userService.FindByUsernameAsync(username);
            if (user == null)
                return new RegistrationResult { Success = false, Error = "Account not found." };
            if (user.IsEmailVerified)
                return new RegistrationResult { Success = true, User = user };

            var otp = await _db.OtpCodes
                .Where(o => o.UserId == user.Id && o.Purpose == "Registration")
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();

            if (otp == null || !otp.IsValid("Registration") || otp.Code != (code ?? "").Trim())
                return new RegistrationResult { Success = false, Error = "That code is invalid or has expired. You can request a new one." };

            // Self-registered members already chose a password up front; an
            // admin-created member never had the chance to, so this is
            // where they set one for the first time.
            if (!user.HasPortalPassword)
            {
                if (!PasswordPolicy.IsValid(newPassword))
                    return new RegistrationResult { Success = false, Error = $"Choose a password to activate your account. {PasswordPolicy.RequirementMessage}" };
                user.PortalPasswordSalt = PasswordHasher.GenerateSalt();
                user.PortalPasswordHash = PasswordHasher.Hash(newPassword, user.PortalPasswordSalt);
            }

            otp.Used = true;
            user.IsEmailVerified = true;
            await _db.SaveChangesAsync();
            return new RegistrationResult { Success = true, User = user };
        }

        public async Task<RegistrationResult> ResendCodeAsync(string username, string purpose)
        {
            var user = await _userService.FindByUsernameAsync(username);
            if (user == null)
                return new RegistrationResult { Success = false, Error = "Account not found." };

            var (subject, intro) = EmailCopyFor(purpose, resend: true);
            var sendResult = await IssueAndSendOtpAsync(user, purpose, subject, intro);
            return new RegistrationResult { Success = true, User = user, EmailSent = sendResult.sent, DevCode = sendResult.devCode };
        }

        // ---- login ------------------------------------------------------------------
        public async Task<AppUser> VerifyLoginAsync(string username, string password)
        {
            var user = await _userService.FindByUsernameAsync(username);
            if (user == null || !user.HasPortalPassword || !user.IsEmailVerified) return null;
            return await VerifyPasswordAsync(user.Id, password) ? user : null;
        }

        // ---- forgot / reset password --------------------------------------------------
        public async Task<RegistrationResult> ForgotPasswordAsync(string usernameOrEmail)
        {
            usernameOrEmail = (usernameOrEmail ?? "").Trim();
            var user = await _userService.FindByUsernameAsync(usernameOrEmail)
                       ?? await _userService.FindByEmailAsync(usernameOrEmail);

            // Deliberately vague on "not found" so this endpoint can't be used
            // to enumerate which usernames/emails exist in the system.
            if (user == null)
                return new RegistrationResult { Success = true, EmailSent = false };

            var sendResult = await IssueAndSendOtpAsync(user, "PasswordReset",
                subject: "Your Sport Facility Hub password reset code",
                bodyIntro: "Here's your password reset code:");

            return new RegistrationResult { Success = true, User = user, EmailSent = sendResult.sent, DevCode = sendResult.devCode };
        }

        public async Task<RegistrationResult> ResetPasswordAsync(string username, string code, string newPassword)
        {
            var user = await _userService.FindByUsernameAsync(username);
            if (user == null)
                return new RegistrationResult { Success = false, Error = "Account not found." };
            if (!PasswordPolicy.IsValid(newPassword))
                return new RegistrationResult { Success = false, Error = PasswordPolicy.RequirementMessage };

            var otp = await _db.OtpCodes
                .Where(o => o.UserId == user.Id && o.Purpose == "PasswordReset")
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();

            if (otp == null || !otp.IsValid("PasswordReset") || otp.Code != (code ?? "").Trim())
                return new RegistrationResult { Success = false, Error = "That code is invalid or has expired. You can request a new one." };

            otp.Used = true;
            await SetPasswordAsync(user.Id, newPassword);
            return new RegistrationResult { Success = true, User = user };
        }

        // ---- in-session password change (still OTP-gated) -----------------------------
        public async Task<RegistrationResult> RequestPasswordChangeAsync(int userId)
        {
            var user = await _userService.GetAsync(userId)
                ?? throw new InvalidOperationException("User not found.");

            var sendResult = await IssueAndSendOtpAsync(user, "PasswordChange",
                subject: "Confirm your Sport Facility Hub password change",
                bodyIntro: "Someone (hopefully you) asked to change the password on your account. Here's your confirmation code:");

            return new RegistrationResult { Success = true, User = user, EmailSent = sendResult.sent, DevCode = sendResult.devCode };
        }

        public async Task<RegistrationResult> ConfirmPasswordChangeAsync(int userId, string code, string newPassword)
        {
            var user = await _userService.GetAsync(userId)
                ?? throw new InvalidOperationException("User not found.");
            if (!PasswordPolicy.IsValid(newPassword))
                return new RegistrationResult { Success = false, Error = PasswordPolicy.RequirementMessage };

            var otp = await _db.OtpCodes
                .Where(o => o.UserId == user.Id && o.Purpose == "PasswordChange")
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();

            if (otp == null || !otp.IsValid("PasswordChange") || otp.Code != (code ?? "").Trim())
                return new RegistrationResult { Success = false, Error = "That code is invalid or has expired. You can request a new one." };

            otp.Used = true;
            await SetPasswordAsync(user.Id, newPassword);
            return new RegistrationResult { Success = true, User = user };
        }

        public async Task SetPasswordAsync(int userId, string newPassword)
        {
            if (!PasswordPolicy.IsValid(newPassword))
                throw new InvalidOperationException(PasswordPolicy.RequirementMessage);

            var user = await _userService.GetAsync(userId)
                ?? throw new InvalidOperationException("User not found.");
            user.PortalPasswordSalt = PasswordHasher.GenerateSalt();
            user.PortalPasswordHash = PasswordHasher.Hash(newPassword, user.PortalPasswordSalt);
            await _userService.UpdateAsync(user);
        }

        public async Task<bool> VerifyPasswordAsync(int userId, string password)
        {
            var user = await _userService.GetAsync(userId);
            if (user == null || !user.HasPortalPassword) return false;
            return PasswordHasher.Verify(password, user.PortalPasswordSalt, user.PortalPasswordHash);
        }

        // ---- admin-assisted registration -----------------------------------------------
        public async Task<RegistrationResult> SendActivationEmailAsync(int userId)
        {
            var user = await _userService.GetAsync(userId)
                ?? throw new InvalidOperationException("User not found.");

            var purpose = user.IsEmailVerified ? "PasswordReset" : "Registration";
            var subject = user.IsEmailVerified
                ? "Reset your Sport Facility Hub password"
                : "Activate your Sport Facility Hub account";
            var intro = user.IsEmailVerified
                ? "An admin asked us to help you reset your password. Here's your code:"
                : $"An admin has set up your membership ({user.MemberId}). Enter this code to activate your account:";

            var sendResult = await IssueAndSendOtpAsync(user, purpose, subject, intro);
            return new RegistrationResult { Success = true, User = user, EmailSent = sendResult.sent, DevCode = sendResult.devCode };
        }

        // ---- shared OTP plumbing ---------------------------------------------------------
        private static (string subject, string intro) EmailCopyFor(string purpose, bool resend)
        {
            return purpose switch
            {
                "Registration" => (resend ? "Your new Sport Facility Hub confirmation code" : "Confirm your Sport Facility Hub registration",
                                    resend ? "Here's your new confirmation code:" : "Enter this code to confirm your registration:"),
                "PasswordChange" => ("Confirm your Sport Facility Hub password change",
                                      "Here's your password change confirmation code:"),
                _ => (resend ? "Your new Sport Facility Hub password reset code" : "Your Sport Facility Hub password reset code",
                       "Here's your password reset code:")
            };
        }

        private async Task<(bool sent, string devCode)> IssueAndSendOtpAsync(AppUser user, string purpose, string subject, string bodyIntro)
        {
            // Invalidate any earlier unused codes for the same purpose so
            // only the most recently issued one can ever be redeemed.
            var previous = await _db.OtpCodes
                .Where(o => o.UserId == user.Id && o.Purpose == purpose && !o.Used)
                .ToListAsync();
            foreach (var p in previous) p.Used = true;

            var code = GenerateNumericCode(OtpLengthDigits);
            _db.OtpCodes.Add(new OtpCode
            {
                UserId = user.Id,
                Code = code,
                Purpose = purpose,
                ExpiresAt = DateTime.Now.AddMinutes(OtpValidMinutes)
            });
            await _db.SaveChangesAsync();

            var body = $"{bodyIntro}\n\n    {code}\n\nThis code expires in {OtpValidMinutes} minutes. " +
                       "If you didn't request this, you can safely ignore this email.";
            var sent = await _emailService.SendAsync(user.Email, subject, body);

            var showDevCode = !sent && bool.Parse(_config["Smtp:DevFallbackShowCode"] ?? "false");
            return (sent, showDevCode ? code : null);
        }

        private static string GenerateNumericCode(int digits)
        {
            var max = (int)Math.Pow(10, digits);
            var value = System.Security.Cryptography.RandomNumberGenerator.GetInt32(0, max);
            return value.ToString(new string('0', digits));
        }

        private async Task<string> NextBarcodeNumberAsync()
        {
            var maxBarcode = 100000;
            var barcodes = await _db.Users.Select(u => u.BarcodeNumber).ToListAsync();
            foreach (var b in barcodes)
            {
                if (long.TryParse(b, out var n) && n > maxBarcode) maxBarcode = (int)n;
            }
            return (maxBarcode + 1).ToString();
        }
    }
}
