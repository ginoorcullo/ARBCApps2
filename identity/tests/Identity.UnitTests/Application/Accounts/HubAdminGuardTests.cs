using Identity.Domain.Accounts;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Accounts;

/// <summary>What counts as "another hub admin", and in which order the guard looks.</summary>
public class HubAdminGuardTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.
    private User _hubAdmin = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        _hubAdmin = _context.AddHubAdmin("boss");
    }

    private Task<Result> TakeAwayAsync() => _context.HubAdmins.TakeAwayAsync(_hubAdmin, CancellationToken.None);

    [Test]
    public async Task AnotherHubAdminWhoseAccountIsOn_IsEnough()
    {
        _context.AddHubAdmin("second");

        Result result = await TakeAwayAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(_context.Apps.Hub.Version, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task OnlyOnesWhoDontCount_IsRefused()
    {
        _context.AddHubAdmin("turned-off").TurnedOff();
        _context.AddUser("conference-admin", conferenceRole: "Admin");

        Result result = await TakeAwayAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.LastHubAdmin));
            Assert.That(_context.Apps.Hub.Version, Is.Zero);
        });
    }

    [Test]
    public async Task TheOtherOneIsTakenAwayWhileTheHubIsRead_IsRefused()
    {
        // The version that is read then already includes that change, so saving would find no conflict. Only a count that is
        // made afterwards notices it.
        User second = _context.AddHubAdmin("second");
        _context.Apps.OnGet = second.TurnOff;

        Result result = await TakeAwayAsync();

        Assert.That(result.Error, Is.EqualTo(AccountErrors.LastHubAdmin));
    }

    [Test]
    public void WithoutTheHub_SaysThatTheMigrationsAreMissing()
    {
        _context.Apps.Apps.Clear();

        Assert.That(async () => await TakeAwayAsync(), Throws.InvalidOperationException.With.Message.Contains("migrations"));
    }
}
