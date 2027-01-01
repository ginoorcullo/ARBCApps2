using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using MediatR;
using Shared.Domain;

namespace Identity.Application.People.ListPeople;

/// <summary>Reads the names, after checking that the caller belongs to the app.</summary>
/// <param name="currentUser">Who is asking.</param>
/// <param name="apps">Finds the role.</param>
/// <param name="queries">Name projection.</param>
public sealed class ListPeopleQueryHandler(ICurrentUser currentUser, IAppRepository apps, IAccountQueries queries)
    : IRequestHandler<ListPeopleQuery, Result<IReadOnlyList<PersonDto>>>
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PersonDto>>> Handle(ListPeopleQuery request, CancellationToken cancellationToken)
    {
        // First, so someone without a role there learns nothing about the app, not even whether it exists. A policy can't
        // check this, because the app is part of the address.
        if (currentUser.RoleIn(request.AppCode) is null)
        {
            return Result.Failure<IReadOnlyList<PersonDto>>(AppErrors.NoAccess);
        }

        App? app = await apps.GetByCodeAsync(request.AppCode, cancellationToken);
        if (app?.FindRole(request.Role) is not AppRole role)
        {
            return Result.Failure<IReadOnlyList<PersonDto>>(AccountErrors.UnknownRole);
        }

        return Result.Success(await queries.ListPeopleAsync(app.Code, role.Name, cancellationToken));
    }
}
