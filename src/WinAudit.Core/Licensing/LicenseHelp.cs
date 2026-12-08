namespace WinAudit.Core
{
    /// <summary>Texts that tell the user how to get, keep and restore the license file.</summary>
    public static class LicenseHelp
    {
        public static string SettingsHint(bool isPro, string storedPath)
        {
            if (isPro)
                return "Файл ліцензії: " + (storedPath ?? LicenseStore.FileName) + ". Збережіть його копію (кнопка «Зберегти копію…» або лист, у якому ви отримали файл). "
                     + "Після переустановлення Windows чи якщо файл зникне, завантажте копію кнопкою «Завантажити файл ліцензії…». "
                     + "Якщо копії немає, надішліть продавцю код комп'ютера: він надішле ліцензію повторно. " + ProductInfo.PurchaseContacts;
            return "Щоб отримати WinAudit Pro, надішліть код комп'ютера продавцю. "
                 + "Якщо ліцензію вже купували, а файл зник, завантажте його збережену копію або попросіть продавця надіслати ліцензію повторно. "
                 + ProductInfo.PurchaseContacts;
        }
    }
}
