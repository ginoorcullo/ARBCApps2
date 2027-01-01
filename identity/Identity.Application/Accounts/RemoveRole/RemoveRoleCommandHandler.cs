using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.RemoveRole;

/// <summary>Removes the role, unless that would take away the last hub admin.</summary>
/// <param name="users">Loads the account.</param>
/// <param name="hubAdmins">Protects the last hub admin.</param>
/// <param name="unitOfWork">Saves the change.</param>
/// <param name="currentUser">The hub admin who removes the role.</param>
/// <param name="securityLog">Records the change.</param>
public sealed class RemoveRoleCommandHandler(
    IUserRepository users,
    HubAdminGuard hubAdmins,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    ISecurityEventLog securityLog) : IRequestHandler<RemoveRoleCommand, Result<AccountDto>>
{
    /// <inheritdoc />
    public async Task<Result<AccountDto>> Handle(RemoveRoleCommand request, CancellationToken cancellationToken)
    {
        User? user = await users.GetByIdAsync(request.AccountId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<AccountDto>(AccountErrors.NotFound);
        }

        if (user.RoleIn(request.AppCode) is not string oldRoleName)
        {
            return Result.Success(AccountDto.From(user));
        }

        if (request.AppCode == App.HubCode && user.IsHubAdmin)
        {
            Result allowed = await hubAdmins.TakeAwayAsync(user, cancellationToken);
            if (allowed.IsFailure)
            {
                return Result.Failure<AccountDto>(allowed.Error);
            }
        }

        user.RemoveRole(request.AppCode);
        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<AccountDto>(saved.Error);
        }

        securityLog.RoleRemoved(user.Id, request.AppCode, oldRoleName, currentUser.UserId);
        return Result.Success(AccountDto.From(user));
    }
}
