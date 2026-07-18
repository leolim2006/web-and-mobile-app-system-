using System.ComponentModel.DataAnnotations;

namespace SportFacilityHub.Models
{
    /// <summary>
    /// A person known to the system via their university ID card (Student,
    /// Faculty, Staff or Admin). Mirrors the python app's "users" table.
    /// This is the record a booking is made against - it is NOT itself a
    /// portal login; see StudentPassword/StudentSalt for the student
    /// self-service portal credentials (StudentAccountController).
    /// </summary>
    public class AppUser
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Name is required.")]
        [StringLength(100)]
        public string Name { get; set; }

        [Required(ErrorMessage = "Role is required.")]
        [RegularExpression("^(Student|Faculty|Staff|Admin)$",
            ErrorMessage = "Role must be Student, Faculty, Staff, or Admin.")]
        public string Role { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Email must be valid, e.g. student@example.com.")]
        [StringLength(150)]
        public string Email { get; set; }

        // Card format: 2 digits + 3 capital letters + 5 digits, e.g. 23WMR12345
        [Required(ErrorMessage = "Student ID is required.")]
        [RegularExpression("^[0-9]{2}[A-Z]{3}[0-9]{5}$",
            ErrorMessage = "Student ID must be 2 digits + 3 capital letters + 5 digits, e.g. 23WMR12345.")]
        [StringLength(10)]
        public string StudentId { get; set; }

        [Required(ErrorMessage = "Card expiry date is required.")]
        [DataType(DataType.Date)]
        public DateTime ExpiryDate { get; set; }

        // Digits only, as printed under the card's barcode (also used to
        // generate a QR code for quick facility check-in).
        [Required(ErrorMessage = "Barcode number is required.")]
        [RegularExpression("^[0-9]{6,14}$", ErrorMessage = "Barcode number must be 6-14 digits.")]
        [StringLength(14)]
        public string BarcodeNumber { get; set; }

        // ---- student self-service portal credentials (nullable until claimed) ----
        public string StudentPasswordHash { get; set; }
        public string StudentPasswordSalt { get; set; }

        [StringLength(300)]
        public string ProfilePicturePath { get; set; }

        public ICollection<Booking> Bookings { get; set; } = new List<Booking>();

        public bool HasPortalPassword => !string.IsNullOrEmpty(StudentPasswordHash);
    }
}
