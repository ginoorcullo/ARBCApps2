namespace Conference.Application.Questions;

/// <summary>
/// What a saved change touched, so open screens know whether to read again (feature 014, research R2, R3).
/// </summary>
public enum QuestionsChangeArea
{
    /// <summary>Only Waiting questions changed (a guest's new question, or rejecting a Waiting one).</summary>
    Pool,

    /// <summary>The queue changed (and possibly the pool): queue, done, send back, reject a queued question, new order.</summary>
    Queue,

    /// <summary>The display switch was turned.</summary>
    Display,
}
