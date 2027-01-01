using Identity.Application.Auth;
using Identity.Application.Auth.GetCurrentUser;
using Identity.Domain.Accounts;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Auth;

/// <summary>See who I am, and what I can open in the hub.</summary>
public class GetCurrentUserQueryHandlerTests
{
    [Test]
    public async Task SignedInUser_GetsTheirProfile()
    {
        AuthTestContext context = new();
        User user = context.AddUser();
        context.GiveRole(user, "hub", "Admin");
        context.CurrentUser.SignIn(user.Id, Guid.CreateVersion7());

        Result<UserProfileDto> result = await new GetCurrentUserQueryHandler(context.CurrentUser, context.AccountQueries)
            .Handle(new GetCurrentUserQuery(), CancellationToken.None);

        UserProfileDto profile = result.Value;
        Assert.Multiple(() =>
        {
            Assert.That(profile.Id, Is.EqualTo(user.Id));
            Assert.That(profile.FirstName, Is.EqualTo("Ana"));
            Assert.That(profile.LastName, Is.EqualTo("Reyes"));
            Assert.That(profile.Email, Is.EqualTo("ana@example.com"));
            Assert.That(profile.Username, Is.EqualTo("ana"));
            Assert.That(
                profile.Roles,
                Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Host", ["hub"] = "Admin" }));
        });
    }

    [Test]
    public async Task SomeoneWithoutARole_GetsTheirProfileWithNoApps()
    {
        AuthTestContext context = new();
        User user = context.AddUser(conferenceRole: null);
        context.CurrentUser.SignIn(user.Id, Guid.CreateVersion7());

        Result<UserProfileDto> result = await new GetCurrentUserQueryHandler(context.CurrentUser, context.AccountQueries)
            .Handle(new GetCurrentUserQuery(), CancellationToken.None);

        Assert.That(result.Value.Roles, Is.Empty);
    }

    [Test]
    public async Task RemovedUser_ReturnsUserNotFound()
    {
        AuthTestContext context = new();
        context.CurrentUser.SignIn(Guid.CreateVersion7(), Guid.CreateVersion7());

        Result<UserProfileDto> result = await new GetCurrentUserQueryHandler(context.CurrentUser, context.AccountQueries)
            .Handle(new GetCurrentUserQuery(), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(AuthErrors.UserNotFound));
    }
}
