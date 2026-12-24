using Conference.Application.Auth.CreateFirstAdmin;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.References;
using Conference.Domain.Users;

namespace Conference.UnitTests.Application.Auth;

/// <summary>FR-003a: the one-off setup step creates exactly one first Admin.</summary>
public class CreateFirstAdminCommandHandlerTests
{
    private static readonly CreateFirstAdminCommand Command = new("Gino", "Admin", "admin@example.com", "admin", "first-password");

    private static CreateFirstAdminCommandHandler Handler(AuthTestContext context) =>
        new(context.Users, context.Hasher, context.UnitOfWork, context.CurrentUser, context.SecurityLog);

    [Test]
    public async Task NoAdmin_CreatesOneWithHashedPassword()
    {
        AuthTestContext context = new();
        context.AddUser("host", accessId: AccessId.Host);

        Result<FirstAdminOutcome> result = await Handler(context).Handle(Command, CancellationToken.None);

        User admin = context.Users.Users.Single(user => user.AccessId == AccessId.Admin);
        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.EqualTo(FirstAdminOutcome.Created));
            Assert.That(admin.Username, Is.EqualTo("admin"));
            Assert.That(admin.Details.Password, Is.EqualTo("hashed:first-password"));
            Assert.That(context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(context.SecurityLog.Events, Does.Contain($"AccountCreated:{admin.Id}:{SystemIdentity.Id}"));
        });
    }

    [Test]
    public async Task AdminExists_CreatesNothing()
    {
        AuthTestContext context = new();
        context.AddUser("existing", accessId: AccessId.Admin);

        Result<FirstAdminOutcome> result = await Handler(context).Handle(Command, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.EqualTo(FirstAdminOutcome.AlreadyExists));
            Assert.That(context.Users.Users, Has.Count.EqualTo(1));
            Assert.That(context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task DuplicateAtSave_ReturnsTheSaveFailure()
    {
        AuthTestContext context = new();
        context.UnitOfWork.FailWith = AuthErrors.EmailInUse;

        Result<FirstAdminOutcome> result = await Handler(context).Handle(Command, CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(AuthErrors.EmailInUse));
    }
}
