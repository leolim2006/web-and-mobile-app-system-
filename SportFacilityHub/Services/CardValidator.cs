using System.Text.RegularExpressions;

namespace SportFacilityHub.Services
{
    public class CardValidationResult
    {
        public bool IsValid { get; set; }
        public string Brand { get; set; } = "Unknown";
        public string Error { get; set; }
    }

    /// <summary>
    /// Validates a card number the same way a real checkout page does
    /// before ever talking to a payment gateway: brand detection by IIN
    /// (the leading digits banks are assigned) and a Luhn checksum, which
    /// every real card number satisfies by design. This does NOT process
    /// a real charge - see PaymentService for why that needs an actual
    /// registered payment gateway, not just correct-looking validation.
    /// </summary>
    public static class CardValidator
    {
        public static CardValidationResult Validate(string cardNumber, string expiryMonthYear, string cvv)
        {
            var digits = new string((cardNumber ?? "").Where(char.IsDigit).ToArray());
            var brand = DetectBrand(digits);

            if (brand == "Unknown")
                return new CardValidationResult { IsValid = false, Error = "Card number isn't recognized as Visa, Mastercard, or American Express." };

            var expectedLengths = brand switch
            {
                "American Express" => new[] { 15 },
                _ => new[] { 16 }
            };
            if (!expectedLengths.Contains(digits.Length))
                return new CardValidationResult { IsValid = false, Brand = brand, Error = $"{brand} card numbers should be {string.Join(" or ", expectedLengths)} digits." };

            if (!PassesLuhnCheck(digits))
                return new CardValidationResult { IsValid = false, Brand = brand, Error = "That card number doesn't look valid (failed the checksum check)." };

            if (!Regex.IsMatch(expiryMonthYear ?? "", @"^(0[1-9]|1[0-2])\/?([0-9]{2})$"))
                return new CardValidationResult { IsValid = false, Brand = brand, Error = "Expiry date must be in MM/YY format." };

            var match = Regex.Match(expiryMonthYear, @"^(0[1-9]|1[0-2])\/?([0-9]{2})$");
            var month = int.Parse(match.Groups[1].Value);
            var year = 2000 + int.Parse(match.Groups[2].Value);
            var expiryDate = new DateTime(year, month, 1).AddMonths(1).AddDays(-1);
            if (expiryDate < DateTime.Today)
                return new CardValidationResult { IsValid = false, Brand = brand, Error = "This card has expired." };

            var cvvLength = brand == "American Express" ? 4 : 3;
            if (!Regex.IsMatch(cvv ?? "", $@"^\d{{{cvvLength}}}$"))
                return new CardValidationResult { IsValid = false, Brand = brand, Error = $"CVV must be {cvvLength} digits for {brand}." };

            return new CardValidationResult { IsValid = true, Brand = brand };
        }

        // IIN (Issuer Identification Number) ranges - the same leading
        // digits every real Visa/Mastercard/Amex card is assigned from.
        public static string DetectBrand(string digitsOnly)
        {
            if (Regex.IsMatch(digitsOnly, @"^4\d{12}(\d{3})?(\d{3})?$")) return "Visa";
            if (Regex.IsMatch(digitsOnly, @"^(5[1-5]\d{2}|222[1-9]|22[3-9]\d|2[3-6]\d{2}|27[01]\d|2720)\d{12}$")) return "Mastercard";
            if (Regex.IsMatch(digitsOnly, @"^3[47]\d{13}$")) return "American Express";
            return "Unknown";
        }

        private static bool PassesLuhnCheck(string digitsOnly)
        {
            var sum = 0;
            var alternate = false;
            for (var i = digitsOnly.Length - 1; i >= 0; i--)
            {
                var n = digitsOnly[i] - '0';
                if (alternate)
                {
                    n *= 2;
                    if (n > 9) n -= 9;
                }
                sum += n;
                alternate = !alternate;
            }
            return sum % 10 == 0;
        }
    }
}
