using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Auth.ResetPassword;

/// <summary>Sets a new password with a reset code (FR-025).</summary>
/// <param name="Code">The code from forgot-password.</param>
/// <param name="NewPassword">The new password, 8 to 128 characters.</param>
public sealed record ResetPasswordCommand(string Code, string NewPassword) : IRequest<Result>;
