using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Questions.SaveQueueOrder;

/// <summary>
/// A host saves a full new queue order, all or nothing (FR-018, FR-019). Both fields stay nullable on purpose, unlike
/// feature 004's commands: 0 is a real version, so defaulting a missing field would hide it. The validator refuses
/// <see langword="null"/>, and the handler reads the values only after it.
/// </summary>
/// <param name="Version">The queue version the host's list was loaded at.</param>
/// <param name="QuestionIds">Every queued question id, in the new order.</param>
public sealed record SaveQueueOrderCommand(int? Version, IReadOnlyList<int>? QuestionIds) : IRequest<Result<QueueDto>>;
