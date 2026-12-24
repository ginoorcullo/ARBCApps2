using System.Collections.Concurrent;
using Conference.Application.Abstractions;
using Conference.Application.Presentations;

namespace Conference.IntegrationTests.Infrastructure.TestDoubles;

/// <summary>An <see cref="IPresentationChangedNotifier"/> that keeps every snapshot it was given.</summary>
public sealed class RecordingPresentationNotifier : IPresentationChangedNotifier
{
    private readonly ConcurrentQueue<ScreenSnapshot> _sent = new();

    /// <summary>The snapshots, in order.</summary>
    public IReadOnlyList<ScreenSnapshot> Sent => _sent.ToList();

    /// <inheritdoc />
    public Task NotifyAsync(ScreenSnapshot snapshot, CancellationToken cancellationToken)
    {
        _sent.Enqueue(snapshot);
        return Task.CompletedTask;
    }
}
