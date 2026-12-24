using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Users;
using MediatR;

namespace Conference.Application.Auth.GetCurrentUser;

/// <summary>
/// Reads the profile from the database, not from the token, so a changed name or access level shows at once.
/// </summary>
/// <param name="currentUser">Who is asking.</param>
/// <param name="queries">Profile projection.</param>
public sealed class GetCurrentUserQueryHandler(ICurrentUser currentUser, IUserQueries queries)
    : IRequestHandler<GetCurrentUserQuery, Result<UserProfileDto>>
{
    /// <inheritdoc />
    public async Task<Result<UserProfileDto>> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        UserProfileDto? profile = await queries.GetProfileAsync(currentUser.UserId, cancellationToken);

        return profile is null ? Result.Failure<UserProfileDto>(AuthErrors.UserNotFound) : Result.Success(profile);
    }
}
