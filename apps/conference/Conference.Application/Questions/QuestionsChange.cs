namespace Conference.Application.Questions;

/// <summary>
/// A saved change that open screens are told about (feature 014, data-model.md). It holds no question id, text,
/// asker, church, position or version (spec FR-004): screens read the details through the usual endpoints, which
/// keep their own access rules.
/// </summary>
/// <remarks>
/// Not a positional record, so its constructor stays private and <see cref="IsDisplayLive"/> can only be set for
/// <see cref="QuestionsChangeArea.Display"/>.
/// </remarks>
public sealed record QuestionsChange
{
    private QuestionsChange(QuestionsChangeArea area, bool? isDisplayLive)
    {
        Area = area;
        IsDisplayLive = isDisplayLive;
    }

    /// <summary>Only Waiting questions changed.</summary>
    public static QuestionsChange Pool { get; } = new(QuestionsChangeArea.Pool, null);

    /// <summary>The queue changed (and possibly the pool).</summary>
    public static QuestionsChange Queue { get; } = new(QuestionsChangeArea.Queue, null);

    /// <summary>What changed.</summary>
    public QuestionsChangeArea Area { get; }

    /// <summary>The switch after the change, for <see cref="QuestionsChangeArea.Display"/> only; otherwise <c>null</c>.</summary>
    public bool? IsDisplayLive { get; }

    /// <summary>The display switch was turned.</summary>
    /// <param name="isLive">Whether the display is Live after the change.</param>
    /// <returns>The change.</returns>
    public static QuestionsChange Display(bool isLive) => new(QuestionsChangeArea.Display, isLive);
}
