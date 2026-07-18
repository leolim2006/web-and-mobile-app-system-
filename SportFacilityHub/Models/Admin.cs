using System.ComponentModel.DataAnnotations;

namespace SportFacilityHub.Models
{
    /// <summary>
    /// Staff/admin login account for the management side of the system
    /// (SECURITY module). Mirrors the python app's "admins" table. Password
    /// is never stored in plain text - see PasswordHasher.
    /// </summary>
    public class Admin
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(50)]
        public string Username { get; set; }

        [Required]
        public string Salt { get; set; }

        [Required]
        public string PasswordHash { get; set; }

        [Required]
        [RegularExpression("^(Admin|Staff)$")]
        public string Role { get; set; } = "Admin";

        [StringLength(300)]
        public string ProfilePicturePath { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
