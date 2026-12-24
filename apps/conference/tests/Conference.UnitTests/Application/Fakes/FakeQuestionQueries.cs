using Conference.Application.Abstractions.Persistence;
using Conference.Application.Display;
using Conference.Application.Questions;
using Conference.Domain.References;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>Returns what the test configures, and records what was asked for.</summary>
public sealed class FakeQuestionQueries : IQuestionQueries
{
    /// <summary>What <see cref="ListAsync"/> returns.</summary>
    public List<QuestionDto> List { get; } = [];

    /// <summary>The questions <see cref="GetByIdAsync"/> can find, by id.</summary>
    public Dictionary<int, QuestionDto> ById { get; } = [];

    /// <summary>Whether <see cref="ListAsync"/> was called.</summary>
    public bool ListCalled { get; private set; }

    /// <summary>The status filter of the last <see cref="ListAsync"/> call.</summary>
    public QuestionStatusId? LastStatus { get; private set; }

    /// <inheritdoc />
    public Task<IReadOnlyList<QuestionDto>> ListAsync(QuestionStatusId? status, CancellationToken cancellationToken)
    {
        ListCalled = true;
        LastStatus = status;
        return Task.FromResult<IReadOnlyList<QuestionDto>>(List);
    }

    /// <inheritdoc />
    public Task<QuestionDto?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(ById.GetValueOrDefault(id));

    /// <summary>What <see cref="GetDisplayAsync"/> returns.</summary>
    public DisplayDto Display { get; set; } = DisplayDto.NotShowing(isLive: false);

    /// <summary>What <see cref="GetSwitchAsync"/> returns.</summary>
    public DisplaySwitchDto Switch { get; set; } = new(false);

    /// <inheritdoc />
    public Task<DisplayDto> GetDisplayAsync(CancellationToken cancellationToken) => Task.FromResult(Display);

    /// <inheritdoc />
    public Task<DisplaySwitchDto> GetSwitchAsync(CancellationToken cancellationToken) => Task.FromResult(Switch);

    /// <summary>The version and switch <see cref="GetQueueAsync"/> reports; the questions come from <see cref="List"/>.</summary>
    public (int Version, bool IsDisplayLive) Queue { get; set; }

    /// <inheritdoc />
    public Task<QueueDto> GetQueueAsync(int maxActive, CancellationToken cancellationToken) =>
        Task.FromResult(new QueueDto(Queue.Version, Queue.IsDisplayLive, maxActive, List));
}
