using System.Linq;
using System.Text;
using WinAudit.Core;
using Xunit;

public class SecretBoxTests
{
    static readonly byte[] Plain = Encoding.UTF8.GetBytes("Інструкція: увімкнути брандмауер");

    [Fact]
    public void RoundTrip()
    {
        var key = SecretBox.NewKey();
        Assert.Equal(Plain, SecretBox.Decrypt(key, SecretBox.Encrypt(key, Plain)));
    }

    [Fact]
    public void WrongKey_ReturnsNull() =>
        Assert.Null(SecretBox.Decrypt(SecretBox.NewKey(), SecretBox.Encrypt(SecretBox.NewKey(), Plain)));

    [Theory]
    [InlineData(0)]      // IV
    [InlineData(20)]     // ciphertext
    [InlineData(-1)]     // MAC (last byte)
    public void FlippedByte_ReturnsNull(int index)
    {
        var key = SecretBox.NewKey();
        var box = SecretBox.Encrypt(key, Plain);
        var i = index < 0 ? box.Length + index : index;
        box[i] ^= 0x01;
        Assert.Null(SecretBox.Decrypt(key, box));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(47)]
    public void Truncated_ReturnsNull(int length)
    {
        var key = SecretBox.NewKey();
        Assert.Null(SecretBox.Decrypt(key, SecretBox.Encrypt(key, Plain).Take(length).ToArray()));
        Assert.Null(SecretBox.Decrypt(key, null));
        Assert.Null(SecretBox.Decrypt(null, SecretBox.Encrypt(key, Plain)));
    }

    [Fact]
    public void Kek_DependsOnPairOrderAndId()
    {
        byte[] a = { 1, 2, 3, 4, 5, 6, 7, 8 }, b = { 9, 10, 11, 12, 13, 14, 15, 16 };
        var k = SecretBox.DeriveKek(a, b, "WA-000001");
        Assert.Equal(32, k.Length);
        Assert.Equal(k, SecretBox.DeriveKek(a, b, "WA-000001"));
        Assert.NotEqual(k, SecretBox.DeriveKek(b, a, "WA-000001"));
        Assert.NotEqual(k, SecretBox.DeriveKek(a, b, "WA-000002"));
    }

    [Fact]
    public void NewKey_Is32RandomBytes()
    {
        var k1 = SecretBox.NewKey();
        Assert.Equal(32, k1.Length);
        Assert.NotEqual(k1, SecretBox.NewKey());
    }
}
