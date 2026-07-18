using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportFacilityHub.Models
{
    /// <summary>Check-in / check-out record. Mirrors "usage_logs" table.</summary>
    public class UsageLog
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int FacilityId { get; set; }
        [ForeignKey(nameof(FacilityId))]
        public Facility Facility { get; set; }

        public int? BookingId { get; set; }
        [ForeignKey(nameof(BookingId))]
        public Booking Booking { get; set; }

        public DateTime? CheckIn { get; set; }
        public DateTime? CheckOut { get; set; }

        [StringLength(300)]
        public string Notes { get; set; }
    }
}
