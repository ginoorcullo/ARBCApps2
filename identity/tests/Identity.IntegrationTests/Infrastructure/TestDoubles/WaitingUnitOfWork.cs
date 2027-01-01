using Identity.Application.Abstractions.Persistence;
using Identity.Infrastructure.Persistence;
using Shared.Domain;

namespace Identity.IntegrationTests.Infrastructure.TestDoubles;

/// <summary>
/// Saves only once two requests have arrived here. So both have read the old values, every time, instead of only when the
/// timing happens to be right.
/// </summary>
/// <param name="inner">The real save.</param>
/// <param name="barrier">Where the two wait for each other.</param>
public sealed class WaitingUnitOfWork(UnitOfWork inner, Barrier barrier) : IUnitOfWork
{
    /// <inheritdoc />
    public async Task<Result> SaveChangesAsync(CancellationToken cancellationToken)
    {
        // On another thread, because waiting here would block the one that the second request may need.
        bool bothArrived = await Task.Run(() => barrier.SignalAndWait(TimeSpan.FromSeconds(10), cancellationToken), cancellationToken);
        Assert.That(bothArrived, Is.True, "The second request never came to its save.");
        return await inner.SaveChangesAsync(cancellationToken);
    }
}
