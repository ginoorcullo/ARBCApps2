using Conference.Application.Abstractions;
using Conference.Application.Presentations;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>Records every screen state a handler announces (feature 016).</summary>
public sealed class FakePresentationChangedNotifier : IPresentationChangedNotifier
{
    private readonly List<ScreenSnapshot> sent = [];

    /// <summary>The snapshots sent, in order.</summary>
    public IReadOnlyList<ScreenSnapshot> Sent => sent;

    /// <inheritdoc />
    public Task NotifyAsync(ScreenSnapshot snapshot, CancellationToken cancellationToken)
    {
        sent.Add(snapshot);
        return Task.CompletedTask;
    }
}
