using FluentValidation.Results;
using Identity.Application.Accounts.CreateAccount;

namespace Identity.UnitTests.Application.Accounts;

/// <summary>All problems of a new account are reported at once.</summary>
public class CreateAccountCommandValidatorTests
{
    private static CreateAccountCommand Valid() =>
        new("Ben", "Cruz", "ben@example.com", "ben", "correct horse battery", new Dictionary<string, string>());

    private static string[] InvalidFields(CreateAccountCommand command)
    {
        ValidationResult result = new CreateAccountCommandValidator().Validate(command);
        return result.Errors.Select(error => error.PropertyName).Distinct().ToArray();
    }

    [Test]
    public void ValidInput_WithoutRoles_Passes() => Assert.That(InvalidFields(Valid()), Is.Empty);

    [Test]
    public void NothingFilledIn_ReportsEveryField() =>
        Assert.That(
            InvalidFields(new CreateAccountCommand("", "", "", "", "", new Dictionary<string, string>())),
            Is.EquivalentTo(new[] { "FirstName", "LastName", "Email", "Username", "Password" }));

    [Test]
    public void ThreeProblems_AreAllReportedAtOnce()
    {
        CreateAccountCommand command = Valid() with { FirstName = " ", Email = "no-at-sign", Password = "short" };

        Assert.That(InvalidFields(command), Is.EquivalentTo(new[] { "FirstName", "Email", "Password" }));
    }

    [Test]
    public void NamesAndUsername_AreAtMost50Characters()
    {
        string tooLong = new('x', 51);
        CreateAccountCommand command = Valid() with { FirstName = tooLong, LastName = tooLong, Username = tooLong };

        Assert.That(InvalidFields(command), Is.EquivalentTo(new[] { "FirstName", "LastName", "Username" }));
    }

    [Test]
    public void EmailOver254Characters_IsRefused() =>
        Assert.That(InvalidFields(Valid() with { Email = new string('e', 250) + "@x.io" }), Is.EqualTo(new[] { "Email" }));
}
