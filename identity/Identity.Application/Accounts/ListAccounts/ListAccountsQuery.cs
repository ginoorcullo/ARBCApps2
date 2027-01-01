using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.ListAccounts;

/// <summary>Lists every account for a hub admin, turned on or off, sorted by last then first name.</summary>
public sealed record ListAccountsQuery : IRequest<Result<IReadOnlyList<AccountDto>>>;
