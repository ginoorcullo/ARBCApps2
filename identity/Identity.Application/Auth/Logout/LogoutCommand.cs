using MediatR;
using Shared.Domain;

namespace Identity.Application.Auth.Logout;

/// <summary>Ends the session the refresh token belongs to. Always succeeds for a well-formed token.</summary>
/// <param name="RefreshToken">Any refresh token of the session to end.</param>
public sealed record LogoutCommand(string RefreshToken) : IRequest<Result>;
