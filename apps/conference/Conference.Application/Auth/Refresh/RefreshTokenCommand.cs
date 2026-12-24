using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Auth.Refresh;

/// <summary>Exchanges a refresh token for a new token pair in the same session (FR-012, FR-013).</summary>
/// <param name="RefreshToken">The refresh token from sign-in or the previous refresh.</param>
public sealed record RefreshTokenCommand(string RefreshToken) : IRequest<Result<AuthTokens>>;
