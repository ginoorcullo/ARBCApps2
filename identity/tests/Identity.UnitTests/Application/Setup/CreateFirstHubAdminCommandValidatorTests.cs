using FluentValidation.Results;
using Identity.Application.Setup.CreateFirstHubAdmin;
using Identity.Domain.Apps;
using Identity.UnitTests.Application.Fakes;

namespace Identity.UnitTests.Application.Setup;

/// <summary>Only the settings that will be used have to be there, and one run names all that are missing.</summary>
public class CreateFirstHubAdminCommandValidatorTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.

    [SetUp]
    public void SetUp() => _context = new AuthTestContext();

    private async Task<IEnumerable<string>> ProblemsAsync(
        string username = "ana",
        string firstName = "Ana",
        string lastName = "Reyes",
        string email = "ana@example.com",
        string password = "first-password")
    {
        ValidationResult result = await new CreateFirstHubAdminCommandValidator(_context.Users)
            .ValidateAsync(new CreateFirstHubAdminCommand(username, firstName, lastName, email, password));
        return result.Errors.Select(error => error.PropertyName).Distinct();
    }

    [Test]
    public async Task NewAccount_WithEverything_Passes() => Assert.That(await ProblemsAsync(), Is.Empty);

    [Test]
    public async Task NewAccount_WithoutTheRest_NamesEachMissingSetting() =>
        Assert.That(
            await ProblemsAsync("ana", "", "", "", ""),
            Is.EquivalentTo(new[] { "FirstName", "LastName", "Email", "Password" }));

    [Test]
    public async Task NothingSet_NamesEverySetting() =>
        Assert.That(
            await ProblemsAsync("", "", "", "", ""),
            Is.EquivalentTo(new[] { "Username", "FirstName", "LastName", "Email", "Password" }));

    [Test]
    public async Task NewAccount_FollowsTheAccountRules() =>
        Assert.That(
            await ProblemsAsync(new string('a', 51), new string('a', 51), " ", "no-at-sign", "short"),
            Is.EquivalentTo(new[] { "Username", "FirstName", "LastName", "Email", "Password" }));

    [Test]
    public async Task ExistingAccount_NeedsOnlyTheUsername()
    {
        _context.AddUser();

        Assert.That(await ProblemsAsync(" ana ", "", "", "", ""), Is.Empty);
    }

    [Test]
    public async Task AHubAdminExists_NeedsNothing()
    {
        _context.GiveRole(_context.AddUser("ben"), App.HubCode, AppRole.HubAdmin);

        Assert.That(await ProblemsAsync("", "", "", "", ""), Is.Empty);
    }
}
