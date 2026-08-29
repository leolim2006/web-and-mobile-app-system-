using System.ComponentModel.DataAnnotations;

namespace SportFacilityHub.ViewModels
{
    /// <summary>
    /// What the member's own Profile page posts to when they edit their
    /// address/phone - deliberately only these fields, so this form can
    /// never touch anything else on the account (see
    /// IUserService.UpdateContactInfoAsync).
    /// </summary>
    public class MemberContactInfoViewModel
    {
        [Required(ErrorMessage = "Home address is required.")]
        [StringLength(300)]
        public string Address { get; set; }

        [Required(ErrorMessage = "Country code is required.")]
        [RegularExpression(@"^\+[0-9]{1,4}$", ErrorMessage = "Country code must look like +60.")]
        public string PhoneCountryCode { get; set; }

        [Required(ErrorMessage = "Phone number is required.")]
        [RegularExpression(@"^[0-9]{6,12}$", ErrorMessage = "Phone number must be 6-12 digits, no spaces or symbols.")]
        public string PhoneNumber { get; set; }
    }
}
