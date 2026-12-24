using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.References;
using Conference.Domain.Users;
using MediatR;

namespace Conference.Application.Auth.CreateFirstAdmin;

/// <summary>Creates the first Admin, or does nothing when an Admin already exists (FR-003a).</summary>
/// <param name="users">Account lookups.</param>
/// <param name="hasher">Hashes the initial password.</param>
/// <param name="unitOfWork">Saves the account.</param>
/// <param name="currentUser">The creator (the system identity, since nobody is signed in).</param>
/// <param name="securityLog">Records the creation.</param>
public sealed class CreateFirstAdminCommandHandler(
    IUserRepository users,
    IPasswordHasher hasher,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    ISecurityEventLog securityLog) : IRequestHandler<CreateFirstAdminCommand, Result<FirstAdminOutcome>>
{
    /// <inheritdoc />
    public async Task<Result<FirstAdminOutcome>> Handle(CreateFirstAdminCommand request, CancellationToken cancellationToken)
    {
        if (await users.AnyAdminAsync(cancellationToken))
        {
            return Result.Success(FirstAdminOutcome.AlreadyExists);
        }

        Result<User> created = User.Create(
            request.FirstName, request.LastName, request.Email, request.Username, AccessId.Admin, hasher.Hash(request.Password));
        if (created.IsFailure)
        {
            return Result.Failure<FirstAdminOutcome>(created.Error);
        }

        users.Add(created.Value);
        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<FirstAdminOutcome>(saved.Error);
        }

        securityLog.AccountCreated(created.Value.Id, currentUser.UserId);
        return Result.Success(FirstAdminOutcome.Created);
    }
}
