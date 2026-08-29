using System.ComponentModel.DataAnnotations;

namespace SportFacilityHub.Models
{
    /// <summary>
    /// A bookable facility at the gym: a court, a group-fitness studio, or a
    /// wellness amenity (pool/sauna/steam room).
    /// </summary>
    public class Facility
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Name is required.")]
        [StringLength(100)]
        public string Name { get; set; }

        [Required(ErrorMessage = "Category is required.")]
        [RegularExpression("^(Court|Studio|Wellness)$",
            ErrorMessage = "Category must be Court, Studio, or Wellness.")]
        public string Category { get; set; }

        [Required(ErrorMessage = "Type is required.")]
        [StringLength(50)]
        public string Type { get; set; }

        [Range(0, 10000, ErrorMessage = "Capacity must be a positive number.")]
        public int Capacity { get; set; }

        [Required(ErrorMessage = "Location is required.")]
        [StringLength(100)]
        public string Location { get; set; }

        [Required]
        [RegularExpression("^(Good|Fair|Under Maintenance|Out of Service)$")]
        public string Condition { get; set; } = "Good";

        [Required]
        [RegularExpression("^(Available|Booked|Maintenance)$")]
        public string Status { get; set; } = "Available";

        [StringLength(300)]
        public string ImagePath { get; set; }

        public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
        public ICollection<MaintenanceLog> MaintenanceLogs { get; set; } = new List<MaintenanceLog>();
        public ICollection<UsageLog> UsageLogs { get; set; } = new List<UsageLog>();

        public bool IsBookable => Condition == "Good" || Condition == "Fair";
    }
}
