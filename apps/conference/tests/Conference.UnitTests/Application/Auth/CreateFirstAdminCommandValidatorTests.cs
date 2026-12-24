using Conference.Application.Auth.CreateFirstAdmin;
using FluentValidation.Results;

namespace Conference.UnitTests.Application.Auth;

public class CreateFirstAdminCommandValidatorTests
{
    private readonly CreateFirstAdminCommandValidator _validator = new();

    private static CreateFirstAdminCommand Valid() => new("Gino", "Admin", "admin@example.com", "admin", "first-password");

    private string[] InvalidFields(CreateFirstAdminCommand command)
    {
        ValidationResult result = _validator.Validate(command);
        return result.Errors.Select(error => error.PropertyName).Distinct().ToArray();
    }

    [Test]
    public void ValidInput_Passes()
    {
        Assert.That(_validator.Validate(Valid()).IsValid, Is.True);
    }

    [Test]
    public void EveryRule_ReportsItsField()
    {
        CreateFirstAdminCommand command = new(
            FirstName: " ",
            LastName: new string('l', 51),
            Email: "no-at-sign",
            Username: new string('u', 51),
            Password: "short");

        Assert.That(InvalidFields(command), Is.EquivalentTo(new[] { "FirstName", "LastName", "Email", "Username", "Password" }));
    }

    [Test]
    public void LengthsAreCheckedAfterTrimming()
    {
        CreateFirstAdminCommand command = Valid() with { FirstName = "  " + new string('f', 50) + "  " };

        Assert.That(_validator.Validate(command).IsValid, Is.True);
    }

    [TestCase(7, false)]
    [TestCase(8, true)]
    [TestCase(128, true)]
    [TestCase(129, false)]
    public void Password_Is8To128Characters(int length, bool valid)
    {
        Assert.That(_validator.Validate(Valid() with { Password = new string('p', length) }).IsValid, Is.EqualTo(valid));
    }

    [Test]
    public void EmailOver254Characters_IsRefused()
    {
        string email = new string('e', 250) + "@x.io";

        Assert.That(InvalidFields(Valid() with { Email = email }), Is.EqualTo(new[] { "Email" }));
    }
}
