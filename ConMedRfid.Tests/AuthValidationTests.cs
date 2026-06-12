using ConMedRfid.Core.Auth;
using Xunit;

namespace ConMedRfid.Tests;

public sealed class AuthValidationTests
{
    [Fact]
    public void ValidateEmail_RejectsInvalid()
    {
        Assert.Throws<InvalidOperationException>(() => AuthValidation.ValidateEmail("not-an-email"));
    }

    [Fact]
    public void NormalizeEmail_Lowercases()
    {
        Assert.Equal("user@conmed.com", AuthValidation.NormalizeEmail("User@ConMed.com"));
    }

    [Fact]
    public void ValidatePassword_EnforcesMinimumLength()
    {
        Assert.Throws<InvalidOperationException>(() => AuthValidation.ValidatePassword("short"));
    }
}
