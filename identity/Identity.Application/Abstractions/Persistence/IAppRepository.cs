using Identity.Domain.Apps;

namespace Identity.Application.Abstractions.Persistence;

/// <summary>Loads the hub's apps. Nothing adds or removes one here, because apps come from migrations.</summary>
public interface IAppRepository
{
    /// <summary>Finds an app by its code, with the roles people can have in it.</summary>
    /// <param name="code">The app's code, for example <see cref="App.HubCode"/>.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The app, or <see langword="null"/>.</returns>
    Task<App?> GetByCodeAsync(string code, CancellationToken cancellationToken);
}
