using Conference.Application.Auth;
using Conference.Application.Auth.Signup;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.References;
using Conference.Domain.Users;

namespace Conference.UnitTests.Application.Auth;

/// <summary>User Story 2: an Admin creates Co-Host (feature 015), Host or Admin accounts (FR-001 to FR-003).</summary>
public class SignupCommandHandlerTests
{
    private static readonly SignupCommand Command =
        new("Ben", "Cruz", "ben@example.com", "ben", "correct horse battery", "Host");

    private static SignupCommandHandler Handler(AuthTestContext context) =>
        new(context.Users, context.Hasher, context.UnitOfWork, context.CurrentUser, context.SecurityLog);

    [Test]
    public async Task CreatesHostWithHashedPassword_AndReturnsProfile()
    {
        AuthTestContext context = new();

        Result<UserProfileDto> result = await Handler(context).Handle(Command, CancellationToken.None);

        User ben = context.Users.Users.Single();
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.EqualTo(new UserProfileDto(ben.Id, "Ben", "Cruz", "ben@example.com", "ben", "Host")));
            Assert.That(ben.AccessId, Is.EqualTo(AccessId.Host));
            Assert.That(ben.Details.Password, Is.EqualTo("hashed:correct horse battery"));
            Assert.That(context.UnitOfWork.SaveCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task AccessLevelIgnoresCase()
    {
        AuthTestContext context = new();

        Result<UserProfileDto> result = await Handler(context).Handle(Command with { AccessLevel = "admin" }, CancellationToken.None);

        Assert.That(result.Value.AccessLevel, Is.EqualTo("Admin"));
    }

    [Test]
    public async Task CreatesSpeaker_SinceFeature016()
    {
        AuthTestContext context = new();

        Result<UserProfileDto> result = await Handler(context).Handle(Command with { AccessLevel = "speaker" }, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(context.Users.Users.Single().AccessId, Is.EqualTo(AccessId.Speaker));
            Assert.That(result.Value.AccessLevel, Is.EqualTo("Speaker"));
        });
    }

    [Test]
    public async Task CreatesCoHost_AndReportsItByItsApiName()
    {
        AuthTestContext context = new();

        Result<UserProfileDto> result = await Handler(context).Handle(Command with { AccessLevel = "cohost" }, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(context.Users.Users.Single().AccessId, Is.EqualTo(AccessId.CoHost));
            Assert.That(result.Value.AccessLevel, Is.EqualTo("CoHost"));
        });
    }

    [Test]
    public async Task ExistingEmailInAnotherCase_IsEmailInUse_AndAddsNothing()
    {
        AuthTestContext context = new();
        context.AddUser("ben");

        Result<UserProfileDto> result = await Handler(context).Handle(
            Command with { Email = "BEN@Example.com", Username = "someone-else" }, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.EmailInUse));
            Assert.That(context.Users.Users, Has.Count.EqualTo(1));
            Assert.That(context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task ExistingUsernameInAnotherCase_IsUsernameTaken_AndAddsNothing()
    {
        AuthTestContext context = new();
        context.AddUser("ben");

        Result<UserProfileDto> result = await Handler(context).Handle(
            Command with { Email = "other@example.com", Username = "BEN" }, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.UsernameTaken));
            Assert.That(context.Users.Users, Has.Count.EqualTo(1));
            Assert.That(context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task ConcurrentDuplicateAtSave_ReturnsTheSaveFailureUnchanged()
    {
        AuthTestContext context = new();
        context.UnitOfWork.FailWith = AuthErrors.UsernameTaken;

        Result<UserProfileDto> result = await Handler(context).Handle(Command, CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(AuthErrors.UsernameTaken));
    }

    [Test]
    public async Task RecordsAccountCreated_WithTheSignedInAdminAsCreator()
    {
        AuthTestContext context = new();
        User admin = context.AddUser("admin", accessId: AccessId.Admin);
        context.CurrentUser.SignIn(admin.Id, Guid.NewGuid());

        await Handler(context).Handle(Command, CancellationToken.None);

        User ben = context.Users.Users.Single(user => user.Username == "ben");
        Assert.That(context.SecurityLog.Events, Does.Contain($"AccountCreated:{ben.Id}:{admin.Id}"));
    }
}
