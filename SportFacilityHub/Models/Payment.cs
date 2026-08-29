using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportFacilityHub.Models
{
    /// <summary>
    /// One monthly membership fee payment. A member's booking access is
    /// gated on having a Payment row that is Status="Paid" and whose
    /// PeriodEnd hasn't passed yet - see PaymentService.HasActiveMembershipAsync.
    /// </summary>
    public class Payment
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int UserId { get; set; }
        [ForeignKey(nameof(UserId))]
        public AppUser User { get; set; }

        [Required]
        public decimal Amount { get; set; }

        [Required]
        [RegularExpression("^(Card|QR)$")]
        public string Method { get; set; }

        [Required]
        [RegularExpression("^(Pending|Paid|Failed)$")]
        public string Status { get; set; } = "Pending";

        // The membership month this payment covers.
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }

        // Card payments: last 4 digits + detected brand only - the full
        // card number is never stored, matching real-world PCI practice.
        [StringLength(4)]
        public string CardLast4 { get; set; }
        [StringLength(20)]
        public string CardBrand { get; set; }

        // QR payments: a unique token embedded in the QR's URL, used to
        // look the pending payment back up when the phone confirms it -
        // the same role $_SERVER-built order id plays in the PHP version.
        [StringLength(64)]
        public string TransactionRef { get; set; }

        // QR payments: the phone number entered on the phone-facing confirm
        // page - the closest fake-payment equivalent of "which e-wallet
        // account paid this."
        [StringLength(20)]
        public string PhoneNumber { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? PaidAt { get; set; }

        [NotMapped]
        public string ReceiptNumber => $"RCPT-{Id:D6}";
    }
}
