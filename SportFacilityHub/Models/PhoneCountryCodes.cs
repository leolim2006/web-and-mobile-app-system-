namespace SportFacilityHub.Models
{
    public record PhoneCountryCode(string Code, string Country);

    /// <summary>
    /// Common country dial codes for the phone-number dropdown on the
    /// admin's Add/Edit Member forms. Not exhaustive (~50 countries covering
    /// the regions members are realistically calling from) - easy to extend
    /// with more entries later if needed.
    /// </summary>
    public static class PhoneCountryCodes
    {
        public static readonly List<PhoneCountryCode> All = new()
        {
            new("+60", "Malaysia"),
            new("+65", "Singapore"),
            new("+62", "Indonesia"),
            new("+66", "Thailand"),
            new("+63", "Philippines"),
            new("+84", "Vietnam"),
            new("+95", "Myanmar"),
            new("+855", "Cambodia"),
            new("+856", "Laos"),
            new("+673", "Brunei"),
            new("+86", "China"),
            new("+852", "Hong Kong"),
            new("+853", "Macau"),
            new("+886", "Taiwan"),
            new("+81", "Japan"),
            new("+82", "South Korea"),
            new("+91", "India"),
            new("+92", "Pakistan"),
            new("+880", "Bangladesh"),
            new("+94", "Sri Lanka"),
            new("+977", "Nepal"),
            new("+61", "Australia"),
            new("+64", "New Zealand"),
            new("+1", "United States / Canada"),
            new("+44", "United Kingdom"),
            new("+353", "Ireland"),
            new("+33", "France"),
            new("+49", "Germany"),
            new("+39", "Italy"),
            new("+34", "Spain"),
            new("+31", "Netherlands"),
            new("+32", "Belgium"),
            new("+41", "Switzerland"),
            new("+43", "Austria"),
            new("+46", "Sweden"),
            new("+47", "Norway"),
            new("+45", "Denmark"),
            new("+358", "Finland"),
            new("+351", "Portugal"),
            new("+30", "Greece"),
            new("+48", "Poland"),
            new("+7", "Russia / Kazakhstan"),
            new("+90", "Turkey"),
            new("+971", "United Arab Emirates"),
            new("+966", "Saudi Arabia"),
            new("+974", "Qatar"),
            new("+965", "Kuwait"),
            new("+20", "Egypt"),
            new("+27", "South Africa"),
            new("+234", "Nigeria"),
            new("+254", "Kenya"),
            new("+55", "Brazil"),
            new("+52", "Mexico"),
            new("+54", "Argentina"),
        };
    }
}
