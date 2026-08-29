using System.ComponentModel.DataAnnotations;

namespace SportFacilityHub.ViewModels
{
    public class CardPaymentViewModel
    {
        [Required(ErrorMessage = "Cardholder name is required.")]
        [Display(Name = "Name on Card")]
        public string CardholderName { get; set; }

        [Required(ErrorMessage = "Card number is required.")]
        [Display(Name = "Card Number")]
        public string CardNumber { get; set; }

        [Required(ErrorMessage = "Expiry date is required.")]
        [Display(Name = "Expiry (MM/YY)")]
        public string ExpiryMonthYear { get; set; }

        [Required(ErrorMessage = "CVV is required.")]
        public string Cvv { get; set; }
    }
}
