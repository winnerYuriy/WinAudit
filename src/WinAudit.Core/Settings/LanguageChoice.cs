namespace WinAudit.Core
{
    /// <summary>Interface language chosen in settings: follow Windows, or always Ukrainian / English.</summary>
    public static class LanguageChoice
    {
        public const string Auto = "auto";
        public const string Uk = "uk";
        public const string En = "en";

        public static string Normalize(string value)
        {
            var v = (value ?? "").Trim().ToLowerInvariant();
            return v == Uk || v == En ? v : Auto;
        }

        /// <summary>Ukrainian for a Ukrainian Windows (or when chosen), English for any other.</summary>
        /// <param name="uiTwoLetter">CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.</param>
        public static string Resolve(string choice, string uiTwoLetter)
        {
            var c = Normalize(choice);
            if (c != Auto) return c;
            return string.Equals(uiTwoLetter, Uk, System.StringComparison.OrdinalIgnoreCase) ? Uk : En;
        }
    }
}
