using Conference.Application.Auth.Logout;
using Conference.Application.Auth.Refresh;

namespace Conference.UnitTests.Application.Auth;

/// <summary>The refresh token is required and at most 100 characters, for refresh and logout alike.</summary>
public class RefreshAndLogoutValidatorTests
{
    private readonly RefreshTokenCommandValidator _refresh = new();
    private readonly LogoutCommandValidator _logout = new();

    [TestCase("", false)]
    [TestCase("   ", false)]
    [TestCase("x", true)]
    public void Token_IsRequired(string token, bool valid)
    {
        // A missing JSON field never reaches here as null: the request records turn it into "".
        Assert.Multiple(() =>
        {
            Assert.That(_refresh.Validate(new RefreshTokenCommand(token)).IsValid, Is.EqualTo(valid));
            Assert.That(_logout.Validate(new LogoutCommand(token)).IsValid, Is.EqualTo(valid));
        });
    }

    [TestCase(100, true)]
    [TestCase(101, false)]
    public void Token_IsAtMost100Characters(int length, bool valid)
    {
        string token = new('t', length);

        Assert.Multiple(() =>
        {
            Assert.That(_refresh.Validate(new RefreshTokenCommand(token)).IsValid, Is.EqualTo(valid));
            Assert.That(_logout.Validate(new LogoutCommand(token)).IsValid, Is.EqualTo(valid));
        });
    }

    [Test]
    public void FieldName_IsRefreshToken()
    {
        string field = _refresh.Validate(new RefreshTokenCommand("")).Errors.Single().PropertyName;

        Assert.That(field, Is.EqualTo("RefreshToken"));
    }
}
