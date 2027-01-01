using Identity.Application.Apps;

namespace Identity.Application.Abstractions.Persistence;

/// <summary>Read-only queries about the hub's apps, projected straight to DTOs.</summary>
public interface IAppQueries
{
    /// <summary>Reads every app, the hub itself included, with the roles people can have in it.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The apps sorted by name, each with its roles sorted by name.</returns>
    Task<IReadOnlyList<AppDto>> ListAppsAsync(CancellationToken cancellationToken);
}
