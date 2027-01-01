using MediatR;
using Shared.Domain;

namespace Identity.Application.Auth.ChangePassword;

/// <summary>The signed-in user replaces their password.</summary>
/// <param name="CurrentPassword">The password in use now; checked like a sign-in.</param>
/// <param name="NewPassword">The new password, 8 to 128 characters, different from the current one.</param>
public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : IRequest<Result>;
