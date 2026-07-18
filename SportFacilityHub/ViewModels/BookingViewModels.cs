using System.ComponentModel.DataAnnotations;

namespace SportFacilityHub.ViewModels
{
    public class BookingCreateViewModel
    {
        [Required(ErrorMessage = "Please choose a facility.")]
        [Display(Name = "Facility")]
        public int FacilityId { get; set; }

        // Only used by the admin-side "New Booking" form, where staff picks
        // the requester. The student portal fills this in from the signed-in
        // account instead - see StudentController.
        [Display(Name = "Requester")]
        public int UserId { get; set; }

        [Required(ErrorMessage = "Booking date is required.")]
        [DataType(DataType.Date)]
        [Display(Name = "Date")]
        public DateTime BookingDate { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "Start time is required.")]
        [DataType(DataType.Time)]
        [Display(Name = "Start Time")]
        public TimeSpan StartTime { get; set; }

        [Required(ErrorMessage = "End time is required.")]
        [DataType(DataType.Time)]
        [Display(Name = "End Time")]
        public TimeSpan EndTime { get; set; }

        [Required(ErrorMessage = "Purpose is required.")]
        [StringLength(200)]
        public string Purpose { get; set; }
    }

    public class RescheduleViewModel
    {
        public int BookingId { get; set; }
        public int FacilityId { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime BookingDate { get; set; }

        [Required]
        [DataType(DataType.Time)]
        public TimeSpan StartTime { get; set; }

        [Required]
        [DataType(DataType.Time)]
        public TimeSpan EndTime { get; set; }
    }
}
