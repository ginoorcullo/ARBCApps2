using Microsoft.Extensions.Logging;

namespace Conference.IntegrationTests.Infrastructure.TestDoubles;

/// <summary>An <see cref="ILogger{T}"/> that keeps every entry, so a test can check what was written.</summary>
/// <typeparam name="T">The category type.</typeparam>
public sealed class CapturingLogger<T> : ILogger<T>
{
    /// <summary>The entries, in order.</summary>
    public List<CapturedLogEntry> Entries { get; } = [];

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Add(new CapturedLogEntry(logLevel, formatter(state, exception)));
}

/// <summary>One entry written to a <see cref="CapturingLogger{T}"/>.</summary>
/// <param name="Level">The level.</param>
/// <param name="Message">The formatted message.</param>
public sealed record CapturedLogEntry(LogLevel Level, string Message);
