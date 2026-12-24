using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Display.GetDisplay;

/// <summary>The display screen asks what to show (FR-023). Admins only; the screen polls it every 2 seconds.</summary>
public sealed record GetDisplayQuery : IRequest<Result<DisplayDto>>;
