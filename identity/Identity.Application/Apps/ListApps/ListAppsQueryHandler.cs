using Identity.Application.Abstractions.Persistence;
using MediatR;
using Shared.Domain;

namespace Identity.Application.Apps.ListApps;

/// <summary>Reads the apps.</summary>
/// <param name="queries">App projection.</param>
public sealed class ListAppsQueryHandler(IAppQueries queries) : IRequestHandler<ListAppsQuery, Result<IReadOnlyList<AppDto>>>
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AppDto>>> Handle(ListAppsQuery request, CancellationToken cancellationToken) =>
        Result.Success(await queries.ListAppsAsync(cancellationToken));
}
