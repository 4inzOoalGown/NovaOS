using System.Security.Cryptography;
using System.Text;
using NovaOS.Core;

namespace NovaOS.UnitTests;

public sealed class AccessTests
{
    private static readonly byte[] Salt = "0123456789abcdef"u8.ToArray();

    [Theory]
    [InlineData("ABCDE", 1)]
    [InlineData("ABCDEFGHJKLMNPQRSTUV", 1000)]
    public void Result_equals_the_one_from_dotnet(string password, int rounds) =>
        Assert.Equal(Rfc2898DeriveBytes.Pbkdf2(Encoding.ASCII.GetBytes(password), Salt, rounds, HashAlgorithmName.SHA256, 32), Access.Derive(Encoding.ASCII.GetBytes(password), Salt, rounds));

    [Fact]
    public void Only_the_right_password_matches()
    {
        var stamp = $"{Convert.ToBase64String(Salt)}.{Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2("ABCDE23456"u8, Salt, 200_000, HashAlgorithmName.SHA256, 32))}";
        Assert.True(Access.Matches("ABCDE-23456", stamp));
        Assert.True(Access.Matches(" abcde 23456 ", stamp));
        Assert.False(Access.Matches("ABCDE-23457", stamp));
        Assert.False(Access.Matches("", stamp));
        Assert.False(Access.Matches(""));
    }
}
