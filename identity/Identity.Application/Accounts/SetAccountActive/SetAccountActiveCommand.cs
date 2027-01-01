using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.SetAccountActive;

/// <summary>
/// A hub admin turns an account off, which shuts the person out of every app within 15 minutes, or on again, with the same
/// roles. Succeeds without changing anything when the account already is as asked.
/// </summary>
/// <param name="AccountId">The account.</param>
/// <param name="IsActive">Whether it must be turned on. Required: a missing value must never turn an account off.</param>
public sealed record SetAccountActiveCommand(Guid AccountId, bool? IsActive) : IRequest<Result<AccountDto>>;
