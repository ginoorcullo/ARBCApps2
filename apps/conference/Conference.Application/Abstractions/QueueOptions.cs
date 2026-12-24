namespace Conference.Application.Abstractions;

/// <summary>
/// Settings for the question queue, bound from the <c>Queue</c> configuration section.
/// </summary>
public sealed class QueueOptions
{
    /// <summary>The configuration section name.</summary>
    public const string SectionName = "Queue";

    /// <summary>
    /// The maximum number of active queue entries (<c>Queue:MaxActiveEntries</c>). Defaults to 10 (FR-020, FR-036).
    /// </summary>
    public int MaxActiveEntries { get; init; } = 10;
}
