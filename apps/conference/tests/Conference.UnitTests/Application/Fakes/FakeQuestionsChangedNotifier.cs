using Conference.Application.Abstractions;
using Conference.Application.Questions;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>Records every change a handler announces, so tests can check what was sent and when (feature 014).</summary>
public sealed class FakeQuestionsChangedNotifier : IQuestionsChangedNotifier
{
    private readonly List<QuestionsChange> sent = [];

    /// <summary>The changes sent, in order.</summary>
    public IReadOnlyList<QuestionsChange> Sent => sent;

    /// <inheritdoc />
    public Task NotifyAsync(QuestionsChange change, CancellationToken cancellationToken)
    {
        sent.Add(change);
        return Task.CompletedTask;
    }
}
