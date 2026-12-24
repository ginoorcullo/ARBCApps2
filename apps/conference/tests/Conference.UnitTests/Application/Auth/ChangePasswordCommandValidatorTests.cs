using Conference.Application.Auth.ChangePassword;

namespace Conference.UnitTests.Application.Auth;

public class ChangePasswordCommandValidatorTests
{
    private readonly ChangePasswordCommandValidator _validator = new();

    private bool IsValid(string current, string newPassword) =>
        _validator.Validate(new ChangePasswordCommand(current, newPassword)).IsValid;

    [Test]
    public void ValidInput_Passes()
    {
        Assert.That(IsValid("old-password", "new-password"), Is.True);
    }

    // Any length from 1 is accepted, so a current password set under older rules still works.
    [TestCase(0, false)]
    [TestCase(1, true)]
    [TestCase(128, true)]
    [TestCase(129, false)]
    public void CurrentPassword_IsRequired_AndAtMost128Characters(int length, bool valid)
    {
        Assert.That(IsValid(new string('c', length), "new-password"), Is.EqualTo(valid));
    }

    [TestCase(7, false)]
    [TestCase(8, true)]
    [TestCase(128, true)]
    [TestCase(129, false)]
    public void NewPassword_Is8To128Characters(int length, bool valid)
    {
        Assert.That(IsValid("old-password", new string('n', length)), Is.EqualTo(valid));
    }

    [Test]
    public void BothProblems_AreReportedAtOnce()
    {
        string[] fields = _validator.Validate(new ChangePasswordCommand("", "short"))
            .Errors.Select(error => error.PropertyName).Distinct().ToArray();

        Assert.That(fields, Is.EquivalentTo(new[] { "CurrentPassword", "NewPassword" }));
    }
}
