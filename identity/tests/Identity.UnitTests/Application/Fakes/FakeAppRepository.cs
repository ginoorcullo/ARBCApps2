using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Apps;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>In-memory apps. Starts with the two that the database has after its first migration.</summary>
public sealed class FakeAppRepository : IAppRepository
{
    /// <summary>The stored apps.</summary>
    public List<App> Apps { get; } = [TestApps.Hub(), TestApps.Conference()];

    /// <summary>The hub itself, to look at its version.</summary>
    public App Hub => Apps.Single(app => app.Code == App.HubCode);

    /// <summary>Runs just before an app is read, so a test can let something happen at that moment.</summary>
    public Action? OnGet { get; set; }

    /// <inheritdoc />
    public Task<App?> GetByCodeAsync(string code, CancellationToken cancellationToken)
    {
        OnGet?.Invoke();
        return Task.FromResult(Apps.SingleOrDefault(app => app.Code == code));
    }
}
