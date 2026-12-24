using Microsoft.Extensions.Options;

namespace Conference.Api.RateLimiting;

/// <summary>
/// Checks <c>QuestionSubmitLimits</c> when the app starts (feature 007). A limit or window below 1 would refuse every
/// question or break the limiter, so the API refuses to start instead, like <c>Queue:MaxActiveEntries</c>.
/// </summary>
public sealed class QuestionSubmitLimitOptionsValidator : IValidateOptions<QuestionSubmitLimitOptions>
{
    /// <summary>Checks that each value is at least 1.</summary>
    /// <param name="name">The options instance name (unused; there is one instance).</param>
    /// <param name="options">The bound settings.</param>
    /// <returns>Success, or one failure message per value below 1.</returns>
    public ValidateOptionsResult Validate(string? name, QuestionSubmitLimitOptions options)
    {
        List<string> failures = [];
        AddIfBelowOne(failures, nameof(QuestionSubmitLimitOptions.PerGuestPermitLimit), options.PerGuestPermitLimit);
        AddIfBelowOne(failures, nameof(QuestionSubmitLimitOptions.PerNetworkPermitLimit), options.PerNetworkPermitLimit);
        AddIfBelowOne(failures, nameof(QuestionSubmitLimitOptions.WindowSeconds), options.WindowSeconds);

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void AddIfBelowOne(List<string> failures, string property, int value)
    {
        if (value < 1)
        {
            failures.Add($"{QuestionSubmitLimitOptions.SectionName}:{property} must be a whole number of at least 1.");
        }
    }
}
