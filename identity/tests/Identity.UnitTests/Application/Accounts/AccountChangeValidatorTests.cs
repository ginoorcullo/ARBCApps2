using Identity.Application.Accounts.GiveRole;
using Identity.Application.Accounts.SetAccountActive;

namespace Identity.UnitTests.Application.Accounts;

/// <summary>The two changes that have a body must say what they want.</summary>
public class AccountChangeValidatorTests
{
    [TestCase("")]
    [TestCase("  ")]
    public void GiveRole_WithoutARole_IsRefused(string role)
    {
        string[] fields = new GiveRoleCommandValidator()
            .Validate(new GiveRoleCommand(Guid.NewGuid(), "conference", role))
            .Errors.Select(error => error.PropertyName)
            .ToArray();

        Assert.That(fields, Is.EqualTo(new[] { "Role" }));
    }

    [Test]
    public void GiveRole_WithARole_Passes() =>
        Assert.That(
            new GiveRoleCommandValidator().Validate(new GiveRoleCommand(Guid.NewGuid(), "conference", "Host")).IsValid, Is.True);

    [Test]
    public void SetAccountActive_WithoutAValue_IsRefused()
    {
        string[] fields = new SetAccountActiveCommandValidator()
            .Validate(new SetAccountActiveCommand(Guid.NewGuid(), null))
            .Errors.Select(error => error.PropertyName)
            .ToArray();

        Assert.That(fields, Is.EqualTo(new[] { "IsActive" }));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void SetAccountActive_WithAValue_Passes(bool isActive) =>
        Assert.That(
            new SetAccountActiveCommandValidator().Validate(new SetAccountActiveCommand(Guid.NewGuid(), isActive)).IsValid,
            Is.True);
}
