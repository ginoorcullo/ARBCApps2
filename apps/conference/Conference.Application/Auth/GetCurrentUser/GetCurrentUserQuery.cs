using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Auth.GetCurrentUser;

/// <summary>Reads the signed-in user's own profile (FR-017). Takes no input: the user comes from the access token.</summary>
public sealed record GetCurrentUserQuery : IRequest<Result<UserProfileDto>>;
