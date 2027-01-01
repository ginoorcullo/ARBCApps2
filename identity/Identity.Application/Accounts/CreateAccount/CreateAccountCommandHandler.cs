using Identity.Application.Abstractions;
using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.CreateAccount;

/// <summary>Creates the account after checking that the roles exist and the email and username are free.</summary>
/// <param name="users">Account lookups.</param>
/// <param name="apps">Finds the roles.</param>
/// <param name="hasher">Hashes the first password.</param>
/// <param name="unitOfWork">Saves the account; turns a duplicate caught by the unique indexes into a Result.</param>
/// <param name="currentUser">The hub admin who creates the account.</param>
/// <param name="securityLog">Records the new account and its roles.</param>
public sealed class CreateAccountCommandHandler(
    IUserRepository users,
    IAppRepository apps,
    IPasswordHasher hasher,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    ISecurityEventLog securityLog) : IRequestHandler<CreateAccountCommand, Result<AccountDto>>
{
    /// <inheritdoc />
    public async Task<Result<AccountDto>> Handle(CreateAccountCommand request, CancellationToken cancellationToken)
    {
        List<AppRole> roles = [];
        foreach ((string appCode, string roleName) in request.Roles)
        {
            App? app = await apps.GetByCodeAsync(appCode, cancellationToken);
            if (app?.FindRole(roleName) is not AppRole role)
            {
                return Result.Failure<AccountDto>(AccountErrors.UnknownRole);
            }

            roles.Add(role);
        }

        string email = request.Email.Trim();
        string username = request.Username.Trim();

        // These checks give the usual case a clear answer. Two requests racing past them are still stopped by the unique
        // indexes, and IUnitOfWork maps that to the same errors.
        if (await users.EmailExistsAsync(email, cancellationToken))
        {
            return Result.Failure<AccountDto>(AuthErrors.EmailInUse);
        }

        if (await users.UsernameExistsAsync(username, cancellationToken))
        {
            return Result.Failure<AccountDto>(AuthErrors.UsernameTaken);
        }

        Result<User> created = User.Create(
            request.FirstName, request.LastName, email, username, hasher.Hash(request.Password));
        if (created.IsFailure)
        {
            return Result.Failure<AccountDto>(created.Error);
        }

        User user = created.Value;
        foreach (AppRole role in roles)
        {
            user.GiveRole(role);
        }

        users.Add(user);
        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<AccountDto>(saved.Error);
        }

        securityLog.AccountCreated(user.Id, currentUser.UserId);
        foreach (AppRole role in roles)
        {
            securityLog.RoleGiven(user.Id, role.AppCode, role.Name, currentUser.UserId);
        }

        return Result.Success(AccountDto.From(user));
    }
}
