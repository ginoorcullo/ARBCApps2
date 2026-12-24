using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Questions.GetQueue;

/// <summary>A host loads the queue, with the version to send back when saving a new order (US6).</summary>
public sealed record GetQueueQuery : IRequest<Result<QueueDto>>;
