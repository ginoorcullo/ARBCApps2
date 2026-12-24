using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.References;
using Conference.Domain.Users;
using MediatR;

namespace Conference.Application.Auth.Signup;

/// <summary>Creates the account after checking that the email and username are free (FR-002).</summary>
/// <param name="users">Account lookups.</param>
/// <param name="hasher">Hashes the initial password.</param>
/// <param name="unitOfWork">Saves the account; turns a duplicate caught by the unique indexes into a Result.</param>
/// <param name="currentUser">The Admin creating the account.</param>
/// <param name="securityLog">Records the creation.</param>
public sealed class SignupCommandHandler(
    IUserRepository users,
    IPasswordHasher hasher,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    ISecurityEventLog securityLog) : IRequestHandler<SignupCommand, Result<UserProfileDto>>
{
    /// <inheritdoc />
    public async Task<Result<UserProfileDto>> Handle(SignupCommand request, CancellationToken cancellationToken)
    {
        string email = request.Email.Trim();
        string username = request.Username.Trim();

        // These checks give the usual case a clear answer. Two signups racing past them are still stopped by the
        // unique indexes, and IUnitOfWork maps that violation to the same errors.
        if (await users.EmailExistsAsync(email, cancellationToken))
        {
            return Result.Failure<UserProfileDto>(AuthErrors.EmailInUse);
        }

        if (await users.UsernameExistsAsync(username, cancellationToken))
        {
            return Result.Failure<UserProfileDto>(AuthErrors.UsernameTaken);
        }

        // The validator already ran, so a missing level here is a programmer error, not user input.
        AccessId accessId = SignupCommand.ParseAccessLevel(request.AccessLevel)
            ?? throw new InvalidOperationException("SignupCommand reached its handler with an access level the validator refuses.");

        Result<User> created = User.Create(
            request.FirstName, request.LastName, email, username, accessId, hasher.Hash(request.Password));
        if (created.IsFailure)
        {
            return Result.Failure<UserProfileDto>(created.Error);
        }

        User user = created.Value;
        users.Add(user);
        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<UserProfileDto>(saved.Error);
        }

        securityLog.AccountCreated(user.Id, currentUser.UserId);
        return Result.Success(new UserProfileDto(
            user.Id, user.FirstName, user.LastName, user.Email, user.Username, user.AccessId.ToString()));
    }
}
