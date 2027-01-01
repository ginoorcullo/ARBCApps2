using MediatR;
using Shared.Domain;

namespace Identity.Application.Auth.ForgotPassword;

/// <summary>Asks for a password reset code. Always succeeds, so it never reveals whether the email exists.</summary>
/// <param name="Email">The account's email.</param>
public sealed record ForgotPasswordCommand(string Email) : IRequest<Result>;
