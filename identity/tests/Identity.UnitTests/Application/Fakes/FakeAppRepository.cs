using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Apps;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>In-memory apps. Starts with the two that the database has after its first migration.</summary>
public sealed class FakeAppRepository : IAppRepository
{
    /// <summary>The stored apps.</summary>
    public List<App> Apps { get; } = [TestApps.Hub(), TestApps.Conference()];

    /// <inheritdoc />
    public Task<App?> GetByCodeAsync(string code, CancellationToken cancellationToken) =>
        Task.FromResult(Apps.SingleOrDefault(app => app.Code == code));
}
