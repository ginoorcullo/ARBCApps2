using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.CreateResetCode;

/// <summary>
/// A hub admin creates a one-time code for someone who forgot their password, and hands it over. The person sets the new
/// password with it, so the hub admin never knows it.
/// </summary>
/// <param name="AccountId">Whose password the code resets.</param>
public sealed record CreateResetCodeCommand(Guid AccountId) : IRequest<Result<ResetCodeDto>>;

/// <summary>A new reset code.</summary>
/// <param name="Code">The plain code. This is the only time it can be seen, because only its hash is stored.</param>
/// <param name="ExpiresAt">When it stops working.</param>
public sealed record ResetCodeDto(string Code, DateTimeOffset ExpiresAt);
