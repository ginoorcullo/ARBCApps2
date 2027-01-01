using MediatR;
using Shared.Domain;

namespace Identity.Application.Apps.ListApps;

/// <summary>Lists every app with its roles, so a hub admin can choose one to give.</summary>
public sealed record ListAppsQuery : IRequest<Result<IReadOnlyList<AppDto>>>;
