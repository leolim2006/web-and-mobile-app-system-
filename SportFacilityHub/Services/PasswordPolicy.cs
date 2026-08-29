using System.Text.RegularExpressions;

namespace SportFacilityHub.Services
{
    /// <summary>
    /// Server-side enforcement of the same password rule as
    /// ViewModels.PasswordRules - every password-setting code path in
    /// MemberAuthService re-checks this, since client-side validation can
    /// always be bypassed by a direct POST.
    /// </summary>
    public static class PasswordPolicy
    {
        private static readonly Regex Rule = new(@"^(?=.*[A-Z])(?=.*[^a-zA-Z0-9]).{8,}$", RegexOptions.Compiled);

        public const string RequirementMessage =
            "Password must be at least 8 characters and include at least one uppercase letter and one special character.";

        public static bool IsValid(string password) => !string.IsNullOrEmpty(password) && Rule.IsMatch(password);
    }
}
