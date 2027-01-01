using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.GiveRole;

/// <summary>Gives the role, or replaces the one the person had in that app.</summary>
/// <param name="users">Loads the account.</param>
/// <param name="apps">Finds the role.</param>
/// <param name="hubAdmins">Protects the last hub admin.</param>
/// <param name="unitOfWork">Saves the change.</param>
/// <param name="currentUser">The hub admin who gives the role.</param>
/// <param name="securityLog">Records the change.</param>
public sealed class GiveRoleCommandHandler(
    IUserRepository users,
    IAppRepository apps,
    HubAdminGuard hubAdmins,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    ISecurityEventLog securityLog) : IRequestHandler<GiveRoleCommand, Result<AccountDto>>
{
    /// <inheritdoc />
    public async Task<Result<AccountDto>> Handle(GiveRoleCommand request, CancellationToken cancellationToken)
    {
        User? user = await users.GetByIdAsync(request.AccountId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<AccountDto>(AccountErrors.NotFound);
        }

        App? app = await apps.GetByCodeAsync(request.AppCode, cancellationToken);
        if (app?.FindRole(request.Role) is not AppRole role)
        {
            return Result.Failure<AccountDto>(AccountErrors.UnknownRole);
        }

        string? oldRoleName = user.RoleIn(app.Code);
        if (oldRoleName == role.Name)
        {
            return Result.Success(AccountDto.From(user));
        }

        // The hub has only one role today. As soon as it gets a second one, replacing Admin by it also takes away a hub admin.
        if (app.Code == App.HubCode && user.IsHubAdmin)
        {
            Result allowed = await hubAdmins.TakeAwayAsync(user, cancellationToken);
            if (allowed.IsFailure)
            {
                return Result.Failure<AccountDto>(allowed.Error);
            }
        }

        user.GiveRole(role);
        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<AccountDto>(saved.Error);
        }

        if (oldRoleName is null)
        {
            securityLog.RoleGiven(user.Id, app.Code, role.Name, currentUser.UserId);
        }
        else
        {
            securityLog.RoleChanged(user.Id, app.Code, oldRoleName, role.Name, currentUser.UserId);
        }

        return Result.Success(AccountDto.From(user));
    }
}
