using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Conference.Infrastructure.Presentations;

/// <summary>
/// Checks <c>PresentationStorage</c> when the app starts (feature 018, research R8). Outside Development all four
/// settings are required, so a release without them never goes live (Render keeps the previous version). In
/// Development it's all or none: none keeps presentations in memory, and a half-filled section is a mistake.
/// </summary>
/// <param name="environment">The hosting environment.</param>
public sealed class PresentationStorageOptionsValidator(IHostEnvironment environment) : IValidateOptions<PresentationStorageOptions>
{
    /// <summary>Checks which settings are set. The message names missing settings, never a value.</summary>
    /// <param name="name">The options instance name (unused; there is one instance).</param>
    /// <param name="options">The bound settings.</param>
    /// <returns>Success, or one failure naming every missing setting.</returns>
    public ValidateOptionsResult Validate(string? name, PresentationStorageOptions options)
    {
        if (options.IsConfigured || (environment.IsDevelopment() && options.IsEmpty))
        {
            return ValidateOptionsResult.Success;
        }

        string missing = string.Join(", ", options.MissingKeys());
        string rule = environment.IsDevelopment()
            ? "In Development, set all four or none (none keeps presentations in memory)."
            : "Outside Development, all four are required to keep presentations in R2 (documentation/r2-setup.md).";
        return ValidateOptionsResult.Fail($"{PresentationStorageOptions.SectionName} settings missing: {missing}. {rule}");
    }
}
