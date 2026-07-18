using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportFacilityHub.Models
{
    /// <summary>Mirrors the python app's "maintenance_logs" table.</summary>
    public class MaintenanceLog
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int FacilityId { get; set; }
        [ForeignKey(nameof(FacilityId))]
        public Facility Facility { get; set; }

        [Required(ErrorMessage = "Log date is required.")]
        [DataType(DataType.Date)]
        public DateTime LogDate { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "Description is required.")]
        [StringLength(500)]
        public string Description { get; set; }

        [Required]
        [RegularExpression("^(Reported|In Progress|Resolved)$")]
        public string Status { get; set; } = "Reported";

        [Required(ErrorMessage = "Reported-by is required.")]
        [StringLength(100)]
        public string ReportedBy { get; set; }
    }
}
