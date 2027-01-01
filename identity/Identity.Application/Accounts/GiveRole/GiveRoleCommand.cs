using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.GiveRole;

/// <summary>
/// A hub admin gives someone a role in an app. It replaces the role they had there. The apps notice it when the person's
/// session renews, within 15 minutes.
/// </summary>
/// <param name="AccountId">Whose role it is.</param>
/// <param name="AppCode">The app's code.</param>
/// <param name="Role">The role's name, exactly as the app has it.</param>
public sealed record GiveRoleCommand(Guid AccountId, string AppCode, string Role) : IRequest<Result<AccountDto>>;
