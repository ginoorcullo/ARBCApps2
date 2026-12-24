using Conference.Application.Auth.ForgotPassword;
using Conference.Application.Auth.ResetPassword;

namespace Conference.UnitTests.Application.Auth;

/// <summary>Shape checks for forgot-password and reset-password (contracts/auth-api.md).</summary>
public class ForgotAndResetValidatorTests
{
    private readonly ForgotPasswordCommandValidator _forgot = new();
    private readonly ResetPasswordCommandValidator _reset = new();

    [TestCase("ana@example.com", true)]
    [TestCase("", false)]
    [TestCase("no-at-sign", false)]
    public void Email_IsRequired_AndContainsAt(string email, bool valid)
    {
        Assert.That(_forgot.Validate(new ForgotPasswordCommand(email)).IsValid, Is.EqualTo(valid));
    }

    [Test]
    public void EmailOver254Characters_IsRefused()
    {
        string email = new string('e', 250) + "@x.io";

        Assert.That(_forgot.Validate(new ForgotPasswordCommand(email)).IsValid, Is.False);
    }

    [TestCase(0, false)]
    [TestCase(43, true)]
    [TestCase(100, true)]
    [TestCase(101, false)]
    public void Code_IsRequired_AndAtMost100Characters(int length, bool valid)
    {
        Assert.That(_reset.Validate(new ResetPasswordCommand(new string('c', length), "new-password")).IsValid, Is.EqualTo(valid));
    }

    [TestCase(7, false)]
    [TestCase(8, true)]
    [TestCase(128, true)]
    [TestCase(129, false)]
    public void NewPassword_Is8To128Characters(int length, bool valid)
    {
        Assert.That(_reset.Validate(new ResetPasswordCommand("code", new string('n', length))).IsValid, Is.EqualTo(valid));
    }
}
