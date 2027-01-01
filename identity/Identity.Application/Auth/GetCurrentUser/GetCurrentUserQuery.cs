using MediatR;
using Shared.Domain;

namespace Identity.Application.Auth.GetCurrentUser;

/// <summary>Reads the signed-in user's own profile. Takes no input: the user comes from the access token.</summary>
public sealed record GetCurrentUserQuery : IRequest<Result<UserProfileDto>>;
