using Conference.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Conference.Api.Presentations;

/// <summary>
/// Checks <c>Presentations</c> when the app starts (feature 016, research R13). A limit below 1, or limits that don't
/// nest (a page larger than a presentation, a presentation larger than the total), would refuse every upload, so the
/// API refuses to start instead.
/// </summary>
public sealed class PresentationOptionsValidator : IValidateOptions<PresentationOptions>
{
    /// <summary>
    /// The most <c>MaxTotalBytes</c> may be: 10 GB, R2's free storage (feature 018). A guard against a typo that would
    /// let presentations grow into a bill.
    /// </summary>
    public const long MaxStoredBytes = 10_737_418_240;

    /// <summary>Checks each value and how they nest.</summary>
    /// <param name="name">The options instance name (unused; there is one instance).</param>
    /// <param name="options">The bound settings.</param>
    /// <returns>Success, or one failure message per problem.</returns>
    public ValidateOptionsResult Validate(string? name, PresentationOptions options)
    {
        List<string> failures = [];
        AddIfBelowOne(failures, nameof(PresentationOptions.MaxPages), options.MaxPages);
        AddIfBelowOne(failures, nameof(PresentationOptions.MaxBytesPerPage), options.MaxBytesPerPage);
        AddIfBelowOne(failures, nameof(PresentationOptions.MaxBytesPerPresentation), options.MaxBytesPerPresentation);
        AddIfBelowOne(failures, nameof(PresentationOptions.MaxTotalBytes), options.MaxTotalBytes);
        AddIfBelowOne(failures, nameof(PresentationOptions.IdleRemovalHours), options.IdleRemovalHours);
        AddIfBelowOne(failures, nameof(PresentationOptions.UploadIdleMinutes), options.UploadIdleMinutes);

        if (options.MaxBytesPerPage > options.MaxBytesPerPresentation || options.MaxBytesPerPresentation > options.MaxTotalBytes)
        {
            failures.Add($"{PresentationOptions.SectionName}: MaxBytesPerPage must be at most MaxBytesPerPresentation, which must be at most MaxTotalBytes.");
        }

        if (options.MaxTotalBytes > MaxStoredBytes)
        {
            failures.Add($"{PresentationOptions.SectionName}:MaxTotalBytes must be at most {MaxStoredBytes} (10 GB, R2's free allowance).");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void AddIfBelowOne(List<string> failures, string property, long value)
    {
        if (value < 1)
        {
            failures.Add($"{PresentationOptions.SectionName}:{property} must be a whole number of at least 1.");
        }
    }
}
