using System.Reflection;
using Conference.Domain.Questions;

namespace Conference.UnitTests.Domain.TestDoubles;

/// <summary>Gives questions created in memory an id, the way the database would on insert.</summary>
/// <remarks>
/// <see cref="QuestionPool.Id"/> has a private setter because the database assigns it, so every question created in
/// a test has id 0. The queue rules match questions by id, so tests need distinct ids. Reflection keeps test-only
/// members out of production code.
/// </remarks>
public static class TestIds
{
    private static readonly PropertyInfo IdProperty =
        typeof(QuestionPool).GetProperty(nameof(QuestionPool.Id), BindingFlags.Public | BindingFlags.Instance)
        ?? throw new InvalidOperationException("QuestionPool.Id not found.");

    /// <summary>Sets the question's id.</summary>
    /// <param name="question">The question.</param>
    /// <param name="id">The id to give it.</param>
    /// <returns>The same question, so calls can be chained.</returns>
    public static QuestionPool Assign(QuestionPool question, int id)
    {
        IdProperty.SetValue(question, id);
        return question;
    }
}
