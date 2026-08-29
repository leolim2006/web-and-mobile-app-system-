using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportFacilityHub.Models
{
    /// <summary>
    /// A gym member (or Staff/Admin) known to the system. A member's
    /// MemberId (e.g. M-0001) is their membership number - it appears on
    /// their card/barcode but is NOT their login credential. Login uses a
    /// separate self-chosen Username (see MemberAuthService), which keeps
    /// "who you are as a member" and "how you sign in" independent, the
    /// same way a gym membership card number and an online account login
    /// are two different things in real life.
    /// </summary>
    public class AppUser
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Name is required.")]
        [StringLength(100)]
        public string Name { get; set; }

        [Required(ErrorMessage = "Role is required.")]
        [RegularExpression("^(Member|Staff|Admin)$",
            ErrorMessage = "Role must be Member, Staff, or Admin.")]
        public string Role { get; set; } = "Member";

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Email must be valid, e.g. name@example.com.")]
        [StringLength(150)]
        public string Email { get; set; }

        // Membership number, e.g. M-0001 - printed on the member's card and
        // used for barcode/QR check-in. NOT used to log in - see Username.
        [Required(ErrorMessage = "Membership ID is required.")]
        [RegularExpression("^M-[0-9]{4,}$",
            ErrorMessage = "Membership ID must look like M-0001.")]
        [StringLength(20)]
        public string MemberId { get; set; }

        [Required(ErrorMessage = "Membership expiry date is required.")]
        [DataType(DataType.Date)]
        public DateTime ExpiryDate { get; set; }

        // Digits only, as printed under the card's barcode (also used to
        // generate a real barcode image for facility check-in).
        [Required(ErrorMessage = "Barcode number is required.")]
        [RegularExpression("^[0-9]{6,14}$", ErrorMessage = "Barcode number must be 6-14 digits.")]
        [StringLength(14)]
        public string BarcodeNumber { get; set; }

        // ---- portal login credentials - separate from MemberId ----------------
        [Required(ErrorMessage = "Username is required.")]
        [RegularExpression("^[a-zA-Z0-9_.-]{3,30}$",
            ErrorMessage = "Username must be 3-30 characters (letters, numbers, . _ - only).")]
        [StringLength(30)]
        public string Username { get; set; }

        public string PortalPasswordHash { get; set; }
        public string PortalPasswordSalt { get; set; }

        // Set once the member confirms the OTP code emailed at registration
        // (or the one an admin sends on their behalf). Login is blocked
        // until this is true.
        public bool IsEmailVerified { get; set; }

        [StringLength(300)]
        public string ProfilePicturePath { get; set; }

        // ---- contact details (admin-managed, optional) -----------------------------
        // Self-registered members don't provide these during signup - an
        // admin fills them in later. Not [Required] for that reason, but
        // still validated (format/length) whenever a value IS provided.
        [StringLength(300)]
        public string Address { get; set; }

        // Dial code, e.g. "+60" - kept separate from the number itself so
        // the number can be validated independently of which country it's
        // for. See PhoneCountryCodes.All for the dropdown list.
        [RegularExpression(@"^\+[0-9]{1,4}$", ErrorMessage = "Country code must look like +60.")]
        [StringLength(5)]
        public string PhoneCountryCode { get; set; }

        [RegularExpression(@"^[0-9]{6,12}$", ErrorMessage = "Phone number must be 6-12 digits, no spaces or symbols.")]
        [StringLength(12)]
        public string PhoneNumber { get; set; }

        [NotMapped]
        public string FullPhoneNumber => string.IsNullOrEmpty(PhoneNumber) ? null : $"{PhoneCountryCode} {PhoneNumber}";

        public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
        public ICollection<OtpCode> OtpCodes { get; set; } = new List<OtpCode>();

        public bool HasPortalPassword => !string.IsNullOrEmpty(PortalPasswordHash);
    }
}
