using Shared.Domain;

namespace Conference.Domain.Presentations;

/// <summary>Expected failures when looking up who the Speakers are.</summary>
public static class SpeakerErrors
{
    /// <summary>
    /// The service that knows the Speakers didn't answer, or not usefully. Nothing was changed; the caller may try again.
    /// </summary>
    public static readonly Error Unavailable = new(
        "Speakers.Unavailable",
        "The list of Speakers can't be reached right now. Try again in a minute.",
        ErrorType.Unavailable);
}
