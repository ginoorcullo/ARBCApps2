using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Questions;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>One queue state in memory, starting as the seeded row would (version 0, display off).</summary>
public sealed class FakeQueueStateRepository : IQueueStateRepository
{
    /// <summary>The state every call returns.</summary>
    public QueueState State { get; } = QueueState.CreateInitial();

    /// <summary>Whether <see cref="GetAsync"/> was called.</summary>
    public bool Loaded { get; private set; }

    /// <inheritdoc />
    public Task<QueueState> GetAsync(CancellationToken cancellationToken)
    {
        Loaded = true;
        return Task.FromResult(State);
    }
}
