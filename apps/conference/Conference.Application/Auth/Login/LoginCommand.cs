using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Auth.Login;

/// <summary>Signs a user in with their email or username and password (FR-007).</summary>
/// <param name="Login">Email or username; surrounding spaces are ignored.</param>
/// <param name="Password">The password, exactly as typed.</param>
public sealed record LoginCommand(string Login, string Password) : IRequest<Result<AuthTokens>>;
