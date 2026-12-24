using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Questions.GetQueue;

/// <summary>Reads the queue through the query projection.</summary>
/// <param name="queries">Question projections.</param>
/// <param name="options">The queue limit, reported with the queue.</param>
public sealed class GetQueueQueryHandler(IQuestionQueries queries, QueueOptions options)
    : IRequestHandler<GetQueueQuery, Result<QueueDto>>
{
    /// <inheritdoc />
    public async Task<Result<QueueDto>> Handle(GetQueueQuery request, CancellationToken cancellationToken) =>
        Result.Success(await queries.GetQueueAsync(options.MaxActiveEntries, cancellationToken));
}
