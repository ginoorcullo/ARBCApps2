namespace Conference.UnitTests.Application.Fakes;

/// <summary>A clock that only moves when the test tells it to.</summary>
public sealed class FixedTimeProvider : TimeProvider
{
    /// <summary>The default start time used by the tests: 2026-01-01T09:00:00Z.</summary>
    public static readonly DateTimeOffset DefaultStart = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The current time. Settable so a test can jump to a moment.</summary>
    public DateTimeOffset UtcNow { get; set; } = DefaultStart;

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => UtcNow;

    /// <summary>Moves the clock forward.</summary>
    /// <param name="by">How far to move it.</param>
    public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);
}
