using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.RemoveRole;

/// <summary>
/// A hub admin takes away someone's role in an app, and with it their access to that app. Succeeds without changing anything
/// when they have no role there.
/// </summary>
/// <param name="AccountId">Whose role it is.</param>
/// <param name="AppCode">The app's code.</param>
public sealed record RemoveRoleCommand(Guid AccountId, string AppCode) : IRequest<Result<AccountDto>>;
