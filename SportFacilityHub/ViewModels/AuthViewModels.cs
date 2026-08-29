using System.ComponentModel.DataAnnotations;

namespace SportFacilityHub.ViewModels
{
    /// <summary>
    /// Shared password strength rule, applied via [RegularExpression] so it
    /// gets both server-side AND free client-side (jQuery Unobtrusive)
    /// validation - no extra JS needed. Requires: 8+ characters, at least
    /// one uppercase letter, at least one special character.
    /// </summary>
    internal static class PasswordRules
    {
        public const string Pattern = @"^(?=.*[A-Z])(?=.*[^a-zA-Z0-9]).{8,}$";
        public const string Message = "Password must be at least 8 characters and include at least one uppercase letter and one special character.";
    }

    public class LoginViewModel
    {
        [Required(ErrorMessage = "Username is required.")]
        public string Username { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [DataType(DataType.Password)]
        public string Password { get; set; }
    }

    public class MemberLoginViewModel
    {
        [Required(ErrorMessage = "Username is required.")]
        public string Username { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [DataType(DataType.Password)]
        public string Password { get; set; }
    }

    public class MemberRegisterViewModel
    {
        [Required(ErrorMessage = "Name is required.")]
        [StringLength(100)]
        public string Name { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress]
        [StringLength(150)]
        public string Email { get; set; }

        [Required(ErrorMessage = "Username is required.")]
        [RegularExpression("^[a-zA-Z0-9_.-]{3,30}$",
            ErrorMessage = "Username must be 3-30 characters (letters, numbers, . _ - only).")]
        public string Username { get; set; }

        [Required(ErrorMessage = "Country code is required.")]
        [RegularExpression(@"^\+[0-9]{1,4}$", ErrorMessage = "Country code must look like +60.")]
        public string PhoneCountryCode { get; set; } = "+60";

        [Required(ErrorMessage = "Phone number is required.")]
        [RegularExpression(@"^[0-9]{6,12}$", ErrorMessage = "Phone number must be 6-12 digits, no spaces or symbols.")]
        public string PhoneNumber { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [RegularExpression(PasswordRules.Pattern, ErrorMessage = PasswordRules.Message)]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        [Required]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; }
    }

    public class ConfirmEmailViewModel
    {
        [Required]
        public string Username { get; set; }

        [Required(ErrorMessage = "Enter the code from your email.")]
        [StringLength(8)]
        [Display(Name = "Confirmation code")]
        public string Code { get; set; }

        // Only shown/required when the account doesn't have a password yet
        // (an admin created it on the member's behalf) - see NeedsPassword.
        public bool NeedsPassword { get; set; }

        [RegularExpression(PasswordRules.Pattern, ErrorMessage = PasswordRules.Message)]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; }
    }

    public class ForgotPasswordViewModel
    {
        [Required(ErrorMessage = "Enter your username or email.")]
        [Display(Name = "Username or email")]
        public string UsernameOrEmail { get; set; }
    }

    public class ResetPasswordViewModel
    {
        [Required]
        public string Username { get; set; }

        [Required(ErrorMessage = "Enter the code from your email.")]
        [StringLength(8)]
        [Display(Name = "Reset code")]
        public string Code { get; set; }

        [Required(ErrorMessage = "New password is required.")]
        [RegularExpression(PasswordRules.Pattern, ErrorMessage = PasswordRules.Message)]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; }

        [Required]
        [DataType(DataType.Password)]
        [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; }
    }

    // Step 2 of the member's self-service "Change Password" flow: they've
    // already asked for a code from their Profile page (see
    // MemberController.RequestPasswordChange) - this confirms it plus the
    // new password, the same OTP-gated shape as a full forgot-password
    // reset, just while already signed in.
    public class ChangePasswordConfirmViewModel
    {
        [Required(ErrorMessage = "Enter the code from your email.")]
        [StringLength(8)]
        [Display(Name = "Confirmation code")]
        public string Code { get; set; }

        [Required(ErrorMessage = "New password is required.")]
        [RegularExpression(PasswordRules.Pattern, ErrorMessage = PasswordRules.Message)]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; }

        [Required]
        [DataType(DataType.Password)]
        [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; }
    }
}
