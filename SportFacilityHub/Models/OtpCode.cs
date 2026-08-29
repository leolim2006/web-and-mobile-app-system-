using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportFacilityHub.Models
{
    /// <summary>
    /// A one-time code emailed to a member to confirm an action -
    /// registration (confirm their email before they can log in), a
    /// forgot-password reset, or an in-session password change. Short-lived
    /// and single-use.
    /// </summary>
    public class OtpCode
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int UserId { get; set; }
        [ForeignKey(nameof(UserId))]
        public AppUser User { get; set; }

        [Required]
        [StringLength(8)]
        public string Code { get; set; }

        [Required]
        [RegularExpression("^(Registration|PasswordReset|PasswordChange)$")]
        public string Purpose { get; set; }

        public DateTime ExpiresAt { get; set; }
        public bool Used { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public bool IsValid(string purpose) =>
            !Used && Purpose == purpose && DateTime.Now <= ExpiresAt;
    }
}
