namespace Conference.IntegrationTests.Infrastructure.TestDoubles;

/// <summary>A clock that only moves when the test tells it to.</summary>
/// <param name="now">The starting time.</param>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    private DateTimeOffset _now = now;

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => _now;

    /// <summary>Moves the clock forward.</summary>
    /// <param name="by">How far to move it.</param>
    public void Advance(TimeSpan by) => _now = _now.Add(by);
}
