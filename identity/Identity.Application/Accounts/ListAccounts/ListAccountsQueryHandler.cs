using Identity.Application.Abstractions.Persistence;
using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.ListAccounts;

/// <summary>Reads the accounts.</summary>
/// <param name="queries">Account projection.</param>
public sealed class ListAccountsQueryHandler(IAccountQueries queries)
    : IRequestHandler<ListAccountsQuery, Result<IReadOnlyList<AccountDto>>>
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AccountDto>>> Handle(ListAccountsQuery request, CancellationToken cancellationToken) =>
        Result.Success(await queries.ListAccountsAsync(cancellationToken));
}
