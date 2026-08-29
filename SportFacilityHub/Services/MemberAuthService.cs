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
        public bool ResumedExisting { get; set; } // true when RegisterAsync resent a code to an abandoned unverified account instead of creating a new one
    }

    public interface IMemberAuthService
    {
        Task<RegistrationResult> RegisterAsync(string name, string email, string username, string password, string phoneCountryCode, string phoneNumber);
        Task<RegistrationResult> ConfirmEmailAsync(string username, string code, string newPassword = null);
        Task<RegistrationResult> ResendCodeAsync(string username, string purpose);
        Task<AppUser> VerifyLoginAsync(string username, string password);
        Task<RegistrationResult> ForgotPasswordAsync(string usernameOrEmail);
        Task<RegistrationResult> ResetPasswordAsync(string username, string code, string newPassword);
        Task SetPasswordAsync(int userId, string newPassword);
        Task<bool> VerifyPasswordAsync(int userId, string password);

        /// <summary>
        /// Checks a code WITHOUT consuming it - used to show a live ✅ next
        /// to the code field the moment someone lands on a page via the
        /// "click here" button in an OTP email, before they've submitted
        /// anything.
        /// </summary>
        Task<bool> ValidateOtpAsync(string username, string code, string purpose);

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
    /// email OTP confirmation, sign-in, and forgot/reset/change password.
    /// Every OTP email includes both a one-click "Confirm" button (which
    /// carries the code in its link so the destination page can
    /// auto-validate it) AND the plain code as a fallback for email clients
    /// that strip links/buttons.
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
        public async Task<RegistrationResult> RegisterAsync(string name, string email, string username, string password, string phoneCountryCode, string phoneNumber)
        {
            name = (name ?? "").Trim();
            email = (email ?? "").Trim();
            username = (username ?? "").Trim();
            phoneCountryCode = (phoneCountryCode ?? "").Trim();
            phoneNumber = (phoneNumber ?? "").Trim();

            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(username))
                return new RegistrationResult { Success = false, Error = "Name, email, and username are all required." };
            if (string.IsNullOrEmpty(phoneCountryCode) || string.IsNullOrEmpty(phoneNumber))
                return new RegistrationResult { Success = false, Error = "Phone number is required." };
            if (!PasswordPolicy.IsValid(password))
                return new RegistrationResult { Success = false, Error = PasswordPolicy.RequirementMessage };

            var existingByUsername = await _userService.FindByUsernameAsync(username);
            if (existingByUsername != null)
            {
                // "Already registered but never confirmed" recovery path:
                // instead of a dead-end "username taken" error for someone
                // who abandoned the flow last time (closed the tab, lost
                // the email, etc.), just resend a fresh code to their
                // existing account and carry on - no duplicate account,
                // no new email prompt for anyone who already has one.
                if (!existingByUsername.IsEmailVerified &&
                    string.Equals(existingByUsername.Email, email, StringComparison.OrdinalIgnoreCase))
                {
                    var resend = await IssueAndSendOtpAsync(existingByUsername, "Registration",
                        subject: "Confirm your Sport Facility Hub registration",
                        bodyIntro: $"Welcome back, {existingByUsername.Name}! Your membership ID is {existingByUsername.MemberId}.",
                        actionKind: "ConfirmEmail",
                        actionLabel: "Confirm My Email");

                    return new RegistrationResult
                    {
                        Success = true,
                        User = existingByUsername,
                        EmailSent = resend.sent,
                        DevCode = resend.devCode,
                        ResumedExisting = true
                    };
                }

                return new RegistrationResult
                {
                    Success = false,
                    Error = existingByUsername.IsEmailVerified
                        ? $"Username '{username}' is already taken. If this is you, sign in instead."
                        : $"Username '{username}' is already taken."
                };
            }

            if (await _userService.FindByEmailAsync(email) != null)
                return new RegistrationResult { Success = false, Error = "An account with that email already exists. Try signing in, or use Forgot Password." };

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
                PhoneCountryCode = phoneCountryCode,
                PhoneNumber = phoneNumber,
                PortalPasswordSalt = salt,
                PortalPasswordHash = PasswordHasher.Hash(password, salt),
                IsEmailVerified = false
            };
            _db.Users.Add(user);
            await _db.SaveChangesAsync();

            var sendResult = await IssueAndSendOtpAsync(user, "Registration",
                subject: "Confirm your Sport Facility Hub registration",
                bodyIntro: $"Welcome, {user.Name}! Your membership ID is {user.MemberId}.",
                actionKind: "ConfirmEmail",
                actionLabel: "Confirm My Email");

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

            var (subject, intro, actionKind, actionLabel) = EmailCopyFor(purpose, resend: true);
            var sendResult = await IssueAndSendOtpAsync(user, purpose, subject, intro, actionKind, actionLabel);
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
                bodyIntro: "Here's your password reset link:",
                actionKind: "ResetPassword",
                actionLabel: "Reset My Password");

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

        public async Task<bool> ValidateOtpAsync(string username, string code, string purpose)
        {
            var user = await _userService.FindByUsernameAsync(username);
            if (user == null) return false;

            var otp = await _db.OtpCodes
                .Where(o => o.UserId == user.Id && o.Purpose == purpose)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();
            return otp != null && otp.IsValid(purpose) && otp.Code == (code ?? "").Trim();
        }

        // ---- in-session password change (still OTP-gated) -----------------------------
        public async Task<RegistrationResult> RequestPasswordChangeAsync(int userId)
        {
            var user = await _userService.GetAsync(userId)
                ?? throw new InvalidOperationException("User not found.");

            var sendResult = await IssueAndSendOtpAsync(user, "PasswordChange",
                subject: "Confirm your Sport Facility Hub password change",
                bodyIntro: "Someone (hopefully you) asked to change the password on your account.",
                actionKind: null, actionLabel: null); // in-session action - no cross-device link needed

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
                ? "An admin asked us to help you reset your password."
                : $"An admin has set up your membership ({user.MemberId}).";
            var actionKind = user.IsEmailVerified ? "ResetPassword" : "ConfirmEmail";
            var actionLabel = user.IsEmailVerified ? "Reset My Password" : "Activate My Account";

            var sendResult = await IssueAndSendOtpAsync(user, purpose, subject, intro, actionKind, actionLabel);
            return new RegistrationResult { Success = true, User = user, EmailSent = sendResult.sent, DevCode = sendResult.devCode };
        }

        // ---- shared OTP plumbing ---------------------------------------------------------
        private static (string subject, string intro, string actionKind, string actionLabel) EmailCopyFor(string purpose, bool resend)
        {
            return purpose switch
            {
                "Registration" => (resend ? "Your new Sport Facility Hub confirmation code" : "Confirm your Sport Facility Hub registration",
                                    resend ? "Here's your new confirmation link:" : "Confirm your registration below:",
                                    "ConfirmEmail", "Confirm My Email"),
                "PasswordChange" => ("Confirm your Sport Facility Hub password change",
                                      "Here's your password change confirmation code:",
                                      null, null),
                _ => (resend ? "Your new Sport Facility Hub password reset code" : "Your Sport Facility Hub password reset code",
                       "Here's your new password reset link:",
                       "ResetPassword", "Reset My Password")
            };
        }

        private async Task<(bool sent, string devCode)> IssueAndSendOtpAsync(
            AppUser user, string purpose, string subject, string bodyIntro, string actionKind, string actionLabel)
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

            // Building a clickable link needs a public base URL a reader's
            // browser can actually reach - reuses the same idea as
            // Payments:PublicBaseUrl. If unset, the button is simply left
            // out and the email falls back to code-only (still fully
            // usable, just requires typing the code in manually).
            var appBaseUrl = _config["App:PublicBaseUrl"]?.Trim().TrimEnd('/');
            string actionUrl = null;
            if (!string.IsNullOrEmpty(appBaseUrl) && actionKind != null)
                actionUrl = $"{appBaseUrl}/MemberAccount/{actionKind}?username={Uri.EscapeDataString(user.Username)}&code={code}";

            var html = BuildOtpEmailHtml(bodyIntro, code, actionUrl, actionLabel, OtpValidMinutes);
            var sent = await _emailService.SendAsync(user.Email, subject, html, isHtml: true);

            var showDevCode = !sent && bool.Parse(_config["Smtp:DevFallbackShowCode"] ?? "false");
            return (sent, showDevCode ? code : null);
        }

        // A simple, centred HTML email card - inline styles throughout
        // since email clients don't support external stylesheets. Shows a
        // big clickable button when a link is available, and always shows
        // the plain code too as a fallback for clients that strip links.
        private static string BuildOtpEmailHtml(string intro, string code, string actionUrl, string actionLabel, int expiryMinutes)
        {
            var buttonHtml = actionUrl != null
                ? $@"<div style=""text-align:center;margin:28px 0;"">
                        <a href=""{actionUrl}"" style=""background:#5b5fef;color:#ffffff;text-decoration:none;
                           font-weight:700;font-size:16px;padding:14px 32px;border-radius:10px;display:inline-block;"">
                           {actionLabel} →
                        </a>
                     </div>
                     <p style=""text-align:center;color:#8a8fa3;font-size:13px;margin:0 0 24px;"">
                        or enter this code manually: <strong style=""color:#191b2b;letter-spacing:2px;"">{code}</strong>
                     </p>"
                : $@"<div style=""text-align:center;margin:28px 0;"">
                        <span style=""display:inline-block;background:#eef0ff;color:#5b5fef;font-size:28px;
                           font-weight:800;letter-spacing:6px;padding:16px 28px;border-radius:12px;"">{code}</span>
                     </div>";

            return $@"
<!DOCTYPE html>
<html>
<body style=""margin:0;padding:32px 16px;background:#f2f3fa;font-family:'Segoe UI',Arial,sans-serif;"">
    <div style=""max-width:420px;margin:0 auto;background:#ffffff;border-radius:16px;padding:32px;box-shadow:0 8px 24px rgba(30,30,70,.08);"">
        <div style=""text-align:center;margin-bottom:8px;font-size:22px;font-weight:800;color:#191b2b;"">🏟️ Sport Facility Hub</div>
        <p style=""color:#4b4f66;font-size:15px;line-height:1.5;text-align:center;margin:16px 0 0;"">{intro}</p>
        {buttonHtml}
        <p style=""text-align:center;color:#8a8fa3;font-size:12px;margin:0;"">
            This link/code expires in {expiryMinutes} minutes. If you didn't request this, you can safely ignore this email.
        </p>
    </div>
</body>
</html>";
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
