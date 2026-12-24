using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Display.GetDisplay;

/// <summary>Reads the display content through the query projection. Read-only: showing changes nothing (FR-025).</summary>
/// <param name="queries">Question projections.</param>
public sealed class GetDisplayQueryHandler(IQuestionQueries queries) : IRequestHandler<GetDisplayQuery, Result<DisplayDto>>
{
    /// <inheritdoc />
    public async Task<Result<DisplayDto>> Handle(GetDisplayQuery request, CancellationToken cancellationToken) =>
        Result.Success(await queries.GetDisplayAsync(cancellationToken));
}
