using MediatR;
using Shared.Domain;

namespace Identity.Application.Auth.ResetPassword;

/// <summary>Sets a new password with a reset code.</summary>
/// <param name="Code">The code the person received.</param>
/// <param name="NewPassword">The new password, 8 to 128 characters.</param>
public sealed record ResetPasswordCommand(string Code, string NewPassword) : IRequest<Result>;
