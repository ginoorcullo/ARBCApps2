using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Shared.Domain;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>Speakers that the test sets, and how often they were asked for.</summary>
public sealed class FakeSpeakerDirectory : ISpeakerDirectory
{
    /// <summary>The Speakers, in the order they are returned.</summary>
    public List<SpeakerDto> Speakers { get; } = [];

    /// <summary>When set, every lookup fails with this.</summary>
    public Error? Failure { get; set; }

    /// <summary>How many lookups were made. A Speaker's own upload makes none.</summary>
    public int Lookups { get; private set; }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<SpeakerDto>>> ListSpeakersAsync(CancellationToken cancellationToken)
    {
        Lookups++;
        return Task.FromResult(Failure is null
            ? Result.Success<IReadOnlyList<SpeakerDto>>(Speakers)
            : Result.Failure<IReadOnlyList<SpeakerDto>>(Failure));
    }
}
