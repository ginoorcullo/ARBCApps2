using Conference.Api.Contracts.Live;

namespace Conference.Api.Hubs;

/// <summary>What the questions hub can call on a connected screen (feature 014, contracts/questions-hub.md).</summary>
public interface IQuestionsClient
{
    /// <summary>Something was saved; the screen reads again. Reaches the browser as <c>questionsChanged</c>.</summary>
    /// <param name="message">What changed.</param>
    /// <returns>A task that completes when the message is handed to the connection.</returns>
    Task QuestionsChanged(QuestionsChangedMessage message);
}
