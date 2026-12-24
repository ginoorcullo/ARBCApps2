using Conference.Domain.Common;
using Conference.Domain.References;

namespace Conference.Domain.Users;

/// <summary>
/// A person with an account. Holds exactly one access level and one set of sign-in details.
/// </summary>
public sealed class User : AuditableEntity
{
    /// <summary>The maximum length of first name, last name and username.</summary>
    public const int MaxNameLength = 50;

    /// <summary>The maximum length of an email address (the standard maximum).</summary>
    public const int MaxEmailLength = 254;

    private User(Guid id, string firstName, string lastName, string email, string username, AccessId accessId, UserDetails details)
    {
        Id = id;
        FirstName = firstName;
        LastName = lastName;
        Email = email;
        Username = username;
        AccessId = accessId;
        Details = details;
    }

    // For EF Core, which loads rows through this constructor. EF sets Details when the user is loaded with
    // Include(u => u.Details); it is only read as null if a caller forgets the Include.
    private User()
    {
        FirstName = string.Empty;
        LastName = string.Empty;
        Email = string.Empty;
        Username = string.Empty;
        Details = null!;
    }

    /// <summary>A time-ordered (version 7) GUID that can't be guessed (FR-025).</summary>
    public Guid Id { get; private set; }

    /// <summary>First name, at most 50 characters.</summary>
    public string FirstName { get; private set; }

    /// <summary>Last name, at most 50 characters.</summary>
    public string LastName { get; private set; }

    /// <summary>Email, at most 254 characters; unique ignoring letter case.</summary>
    public string Email { get; private set; }

    /// <summary>Username, at most 50 characters; unique ignoring letter case.</summary>
    public string Username { get; private set; }

    /// <summary>The single access level this user holds (FR-010).</summary>
    public AccessId AccessId { get; private set; }

    /// <summary>The sign-in details (password hash).</summary>
    public UserDetails Details { get; private set; }

    /// <summary>Consecutive failed sign-ins (and wrong current passwords) since the last success or lockout.</summary>
    public int FailedSignInCount { get; private set; }

    /// <summary>When set and in the future, sign-in is refused (FR-011).</summary>
    public DateTimeOffset? LockoutEndsAt { get; private set; }

    /// <summary>
    /// Creates a user. Inputs are trimmed. Duplicate email or username is detected by the database, because it
    /// depends on other rows.
    /// </summary>
    /// <param name="firstName">Required, at most 50 characters.</param>
    /// <param name="lastName">Required, at most 50 characters.</param>
    /// <param name="email">Required, contains @, at most 254 characters.</param>
    /// <param name="username">Required, at most 50 characters.</param>
    /// <param name="accessId">The access level.</param>
    /// <param name="passwordHash">An already-hashed password. Never plain text.</param>
    /// <returns>The new user, or the first validation error.</returns>
    public static Result<User> Create(
        string firstName,
        string lastName,
        string email,
        string username,
        AccessId accessId,
        string passwordHash)
    {
        firstName = firstName.Trim();
        lastName = lastName.Trim();
        email = email.Trim();
        username = username.Trim();

        Error? error = Required(firstName, UserErrors.FirstNameRequired)
            ?? MaxLength(firstName, MaxNameLength, UserErrors.FirstNameTooLong)
            ?? Required(lastName, UserErrors.LastNameRequired)
            ?? MaxLength(lastName, MaxNameLength, UserErrors.LastNameTooLong)
            ?? Required(email, UserErrors.EmailRequired)
            ?? MaxLength(email, MaxEmailLength, UserErrors.EmailTooLong)
            ?? (email.Contains('@') ? null : UserErrors.EmailInvalid)
            ?? Required(username, UserErrors.UsernameRequired)
            ?? MaxLength(username, MaxNameLength, UserErrors.UsernameTooLong)
            ?? Required(passwordHash, UserErrors.PasswordHashRequired);

        if (error is not null)
        {
            return Result.Failure<User>(error);
        }

        Guid id = Guid.CreateVersion7();
        return Result.Success(new User(id, firstName, lastName, email, username, accessId, new UserDetails(id, passwordHash)));
    }

    /// <summary>Replaces the stored password hash.</summary>
    /// <param name="passwordHash">An already-hashed password.</param>
    /// <returns>Success, or <see cref="UserErrors.PasswordHashRequired"/>.</returns>
    public Result ChangePasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            return Result.Failure(UserErrors.PasswordHashRequired);
        }

        Details.ReplacePassword(passwordHash);
        return Result.Success();
    }

    /// <summary>Whether sign-in is blocked at <paramref name="now"/>.</summary>
    /// <param name="now">The current time.</param>
    /// <returns><see langword="true"/> while a lockout is in force.</returns>
    public bool IsLockedOut(DateTimeOffset now) => LockoutEndsAt is DateTimeOffset end && end > now;

    /// <summary>
    /// Counts a failed sign-in (or wrong current password). Reaching <paramref name="maxAttempts"/> locks the account
    /// for <paramref name="lockoutDuration"/> and starts the count again, so a new round begins once the lock ends.
    /// </summary>
    /// <param name="now">The current time.</param>
    /// <param name="maxAttempts">Failures that trigger a lockout.</param>
    /// <param name="lockoutDuration">How long the lockout lasts.</param>
    /// <returns><see langword="true"/> when this failure locked the account.</returns>
    public bool RecordFailedSignIn(DateTimeOffset now, int maxAttempts, TimeSpan lockoutDuration)
    {
        FailedSignInCount++;
        if (FailedSignInCount < maxAttempts)
        {
            return false;
        }

        LockoutEndsAt = now + lockoutDuration;
        FailedSignInCount = 0;
        return true;
    }

    /// <summary>Records a successful sign-in: the failure count and any lockout are cleared.</summary>
    public void RecordSuccessfulSignIn() => ClearLockout();

    /// <summary>Clears the failure count and any lockout (also used after a password reset).</summary>
    public void ClearLockout()
    {
        FailedSignInCount = 0;
        LockoutEndsAt = null;
    }

    private static Error? Required(string value, Error error) => string.IsNullOrWhiteSpace(value) ? error : null;

    private static Error? MaxLength(string value, int max, Error error) => value.Length > max ? error : null;
}
