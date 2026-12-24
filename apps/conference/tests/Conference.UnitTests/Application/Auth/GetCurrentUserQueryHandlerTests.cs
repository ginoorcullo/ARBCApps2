using Conference.Application.Auth;
using Conference.Application.Auth.GetCurrentUser;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.Users;

namespace Conference.UnitTests.Application.Auth;

/// <summary>User Story 1: see who I am (FR-017).</summary>
public class GetCurrentUserQueryHandlerTests
{
    [Test]
    public async Task SignedInUser_GetsTheirProfile()
    {
        AuthTestContext context = new();
        User user = context.AddUser();
        context.CurrentUser.SignIn(user.Id, Guid.CreateVersion7());

        Result<UserProfileDto> result = await new GetCurrentUserQueryHandler(context.CurrentUser, context.UserQueries)
            .Handle(new GetCurrentUserQuery(), CancellationToken.None);

        Assert.That(result.Value, Is.EqualTo(new UserProfileDto(user.Id, "Ana", "Reyes", "ana@example.com", "ana", "Host")));
    }

    [Test]
    public async Task RemovedUser_ReturnsUserNotFound()
    {
        AuthTestContext context = new();
        context.CurrentUser.SignIn(Guid.CreateVersion7(), Guid.CreateVersion7());

        Result<UserProfileDto> result = await new GetCurrentUserQueryHandler(context.CurrentUser, context.UserQueries)
            .Handle(new GetCurrentUserQuery(), CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(AuthErrors.UserNotFound));
    }
}
