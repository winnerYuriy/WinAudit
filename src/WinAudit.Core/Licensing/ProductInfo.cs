namespace WinAudit.Core
{
    public static class ProductInfo
    {
        public const string ProName = "WinAudit Pro";
        /// <summary>Where to buy, in Ukrainian (the text of "product.contacts").</summary>
        public const string PurchaseContacts = "Telegram-бот: t.me/WinAuditProBot · сайт: winaudit.pages.dev";

        public static string Contacts(string lang) { return Texts.Get(lang, "product.contacts"); }
    }
}
