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

        // Staff/admin ID, e.g. A-0001 - auto-assigned sequentially, shown
        // in the admin nav bar next to the username.
        [Required]
        [RegularExpression("^A-[0-9]{4,}$", ErrorMessage = "Admin ID must look like A-0001.")]
        [StringLength(20)]
        public string AdminId { get; set; }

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
