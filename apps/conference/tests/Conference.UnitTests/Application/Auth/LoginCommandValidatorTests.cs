using Conference.Application.Auth.Login;
using FluentValidation.Results;

namespace Conference.UnitTests.Application.Auth;

public class LoginCommandValidatorTests
{
    private readonly LoginCommandValidator _validator = new();

    [Test]
    public void ValidInput_Passes()
    {
        Assert.That(_validator.Validate(new LoginCommand("ana", "secret-password")).IsValid, Is.True);
    }

    [Test]
    public void BlankLoginAndPassword_BothReported()
    {
        ValidationResult result = _validator.Validate(new LoginCommand("", ""));

        Assert.That(result.Errors.Select(error => error.PropertyName), Is.EquivalentTo(new[] { "Login", "Password" }));
    }

    [Test]
    public void OversizeInput_IsRefusedBeforeAnyCheck()
    {
        ValidationResult result = _validator.Validate(new LoginCommand(new string('a', 255), new string('p', 10_000)));

        Assert.That(result.Errors.Select(error => error.PropertyName), Is.EquivalentTo(new[] { "Login", "Password" }));
    }
}
