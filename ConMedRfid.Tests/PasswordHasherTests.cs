using ConMedRfid.Infrastructure.Services;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class PasswordHasherTests
{
    [Fact]
    public void CreateHash_AndVerify_RoundTrip()
    {
        var hash = PasswordHasher.CreateHash("password123");
        Assert.StartsWith("pbkdf2.", hash);
        Assert.True(PasswordHasher.Verify("password123", hash));
        Assert.False(PasswordHasher.Verify("wrong-password", hash));
    }

    [Fact]
    public void Verify_RejectsMalformedHash()
    {
        Assert.False(PasswordHasher.Verify("password123", "invalid"));
    }
}
