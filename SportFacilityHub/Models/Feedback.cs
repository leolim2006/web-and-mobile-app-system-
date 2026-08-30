using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportFacilityHub.Models
{
    /// <summary>
    /// Free-text feedback submitted from the footer's "Feedback" link -
    /// available to anyone (member, staff, or an anonymous visitor on the
    /// login page), with up to 5 attached photos. Shown to admins on the
    /// Report page.
    /// </summary>
    public class Feedback
    {
        [Key]
        public int Id { get; set; }

        // Nullable - an anonymous visitor (e.g. on the login page, before
        // signing in) can submit feedback too.
        public int? SubmittedByUserId { get; set; }
        [ForeignKey(nameof(SubmittedByUserId))]
        public AppUser SubmittedByUser { get; set; }

        [Required(ErrorMessage = "Please enter a title.")]
        [StringLength(150, ErrorMessage = "Title is too long - please keep it under 150 characters.")]
        public string Title { get; set; }

        [Required(ErrorMessage = "Please enter your feedback.")]
        [StringLength(3000, ErrorMessage = "Feedback is too long - please keep it under 500 words.")]
        public string Message { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public ICollection<FeedbackImage> Images { get; set; } = new List<FeedbackImage>();
    }

    /// <summary>One uploaded photo attached to a Feedback submission (max 5 per submission).</summary>
    public class FeedbackImage
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int FeedbackId { get; set; }
        [ForeignKey(nameof(FeedbackId))]
        public Feedback Feedback { get; set; }

        [Required]
        [StringLength(300)]
        public string ImagePath { get; set; }
    }
}
