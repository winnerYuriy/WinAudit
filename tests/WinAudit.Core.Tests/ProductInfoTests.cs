using WinAudit.Core;
using Xunit;

public class ProductInfoTests
{
    [Fact]
    public void PurchaseContacts_PointToTheBotAndTheSite()
    {
        Assert.Contains("t.me/WinAuditProBot", ProductInfo.PurchaseContacts);
        Assert.Contains("winaudit.pages.dev", ProductInfo.PurchaseContacts);
    }
}
