using Identity.Application.Accounts.CreateResetCode;
using Identity.Domain.Accounts;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Accounts;

/// <summary>A hub admin gets a code once, to hand over to someone who forgot their password.</summary>
public class CreateResetCodeCommandHandlerTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.
    private User _hubAdmin = null!;
    private User _ana = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        _hubAdmin = _context.SignInHubAdmin();
        _ana = _context.AddUser();
    }

    private Task<Result<ResetCodeDto>> CreateAsync(Guid accountId) =>
        new CreateResetCodeCommandHandler(
                _context.Users,
                _context.ResetCodes,
                _context.Secrets,
                _context.UnitOfWork,
                _context.Options,
                _context.CurrentUser,
                _context.Time,
                _context.SecurityLog)
            .Handle(new CreateResetCodeCommand(accountId), CancellationToken.None);

    [Test]
    public async Task ReturnsTheCode_AndStoresOnlyItsHash()
    {
        Result<ResetCodeDto> result = await CreateAsync(_ana.Id);

        PasswordResetCode stored = _context.ResetCodes.Codes.Single();
        Assert.Multiple(() =>
        {
            Assert.That(stored.UserId, Is.EqualTo(_ana.Id));
            Assert.That(stored.CodeHash, Is.EqualTo(_context.Secrets.Hash(result.Value.Code)));
            Assert.That(stored.CodeHash, Is.Not.EqualTo(result.Value.Code));
            Assert.That(stored.RequestedByAdmin, Is.True);
            Assert.That(stored.ExpiresAt, Is.EqualTo(_context.Time.UtcNow.AddMinutes(30)));
            Assert.That(result.Value.ExpiresAt, Is.EqualTo(stored.ExpiresAt));
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(_context.ResetSender.Sent, Is.Empty, "The hub admin hands it over.");
        });
    }

    [Test]
    public async Task RecordsWhoCreatedIt_ButNeverTheCode()
    {
        Result<ResetCodeDto> result = await CreateAsync(_ana.Id);

        Assert.Multiple(() =>
        {
            Assert.That(
                _context.SecurityLog.Events, Is.EqualTo(new[] { $"ResetCodeCreated:{_ana.Id}:{_hubAdmin.Id}" }));
            Assert.That(_context.SecurityLog.Events.Single(), Does.Not.Contain(result.Value.Code));
        });
    }

    [Test]
    public async Task ANewCode_CancelsTheOlderOnes_WhoeverAskedForThem()
    {
        PasswordResetCode requested = PasswordResetCode.Issue(
            _ana.Id, "hash:requested", _context.Time.UtcNow.AddMinutes(30), requestedByAdmin: false);
        _context.ResetCodes.Add(requested);
        await CreateAsync(_ana.Id);

        Result<ResetCodeDto> latest = await CreateAsync(_ana.Id);

        string[] usable = _context.ResetCodes.Codes
            .Where(code => code.IsUsable(_context.Time.UtcNow))
            .Select(code => code.CodeHash)
            .ToArray();
        Assert.That(usable, Is.EqualTo(new[] { _context.Secrets.Hash(latest.Value.Code) }));
    }

    [Test]
    public async Task TheHourlyLimit_DoesntApply()
    {
        for (int i = 0; i < _context.Options.MaxResetCodesPerHour; i++)
        {
            await CreateAsync(_ana.Id);
        }

        Result<ResetCodeDto> oneMore = await CreateAsync(_ana.Id);

        Assert.That(oneMore.IsSuccess, Is.True);
    }

    [Test]
    public async Task UnknownAccount_IsNotFound()
    {
        Result<ResetCodeDto> result = await CreateAsync(Guid.NewGuid());

        Assert.That(result.Error, Is.EqualTo(AccountErrors.NotFound));
    }

    [Test]
    public async Task AccountThatIsOff_GetsNoCode()
    {
        _ana.TurnOff();

        Result<ResetCodeDto> result = await CreateAsync(_ana.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.TurnedOff));
            Assert.That(_context.ResetCodes.Codes, Is.Empty);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task FailedSave_GivesNoCode_AndIsNotLoggedAsDone()
    {
        _context.UnitOfWork.FailWith = AccountErrors.ChangedByOthers;

        Result<ResetCodeDto> result = await CreateAsync(_ana.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.ChangedByOthers));
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }
}
