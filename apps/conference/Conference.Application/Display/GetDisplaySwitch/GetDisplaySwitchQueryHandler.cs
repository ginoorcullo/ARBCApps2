using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Display.GetDisplaySwitch;

/// <summary>Reads the switch through the query projection.</summary>
/// <param name="queries">Question projections.</param>
public sealed class GetDisplaySwitchQueryHandler(IQuestionQueries queries)
    : IRequestHandler<GetDisplaySwitchQuery, Result<DisplaySwitchDto>>
{
    /// <inheritdoc />
    public async Task<Result<DisplaySwitchDto>> Handle(GetDisplaySwitchQuery request, CancellationToken cancellationToken) =>
        Result.Success(await queries.GetSwitchAsync(cancellationToken));
}
