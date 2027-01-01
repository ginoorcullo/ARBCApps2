using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using MediatR;
using Shared.Domain;

namespace Identity.Application.Setup.CreateFirstHubAdmin;

/// <summary>Gives the first hub admin their role, and creates the account when it doesn't exist yet.</summary>
/// <param name="users">Account lookups.</param>
/// <param name="apps">Finds the hub's admin role.</param>
/// <param name="hasher">Hashes the initial password.</param>
/// <param name="unitOfWork">Saves the change.</param>
/// <param name="currentUser">Who does it (the system identity, since nobody is signed in).</param>
/// <param name="securityLog">Records the new account and role.</param>
public sealed class CreateFirstHubAdminCommandHandler(
    IUserRepository users,
    IAppRepository apps,
    IPasswordHasher hasher,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    ISecurityEventLog securityLog) : IRequestHandler<CreateFirstHubAdminCommand, Result<FirstHubAdminOutcome>>
{
    /// <inheritdoc />
    public async Task<Result<FirstHubAdminOutcome>> Handle(CreateFirstHubAdminCommand request, CancellationToken cancellationToken)
    {
        if (await users.AnyHubAdminAsync(cancellationToken))
        {
            return Result.Success(FirstHubAdminOutcome.AlreadyExists);
        }

        App? hub = await apps.GetByCodeAsync(App.HubCode, cancellationToken);
        AppRole hubAdmin = hub?.FindRole(AppRole.HubAdmin)
            ?? throw new InvalidOperationException("The hub's admin role isn't in the database. Apply the migrations first.");

        User? user = await users.GetByUsernameAsync(request.Username.Trim(), cancellationToken);
        bool isNew = user is null;
        if (user is null)
        {
            Result<User> created = User.Create(
                request.FirstName, request.LastName, request.Email, request.Username, hasher.Hash(request.Password));
            if (created.IsFailure)
            {
                return Result.Failure<FirstHubAdminOutcome>(created.Error);
            }

            user = created.Value;
            users.Add(user);
        }
        else if (!user.IsActive)
        {
            // A hub admin who can't sign in helps nobody, and turning an account on isn't this command's decision.
            return Result.Failure<FirstHubAdminOutcome>(AccountErrors.TurnedOff);
        }

        user.GiveRole(hubAdmin);

        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<FirstHubAdminOutcome>(saved.Error);
        }

        if (isNew)
        {
            securityLog.AccountCreated(user.Id, currentUser.UserId);
        }

        securityLog.RoleGiven(user.Id, hubAdmin.AppCode, hubAdmin.Name, currentUser.UserId);
        return Result.Success(isNew ? FirstHubAdminOutcome.AccountCreated : FirstHubAdminOutcome.RoleGivenToExistingAccount);
    }
}
