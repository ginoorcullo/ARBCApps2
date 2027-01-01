using Identity.Domain.Apps;
using Shared.Domain;

namespace Identity.Domain.Accounts;

/// <summary>
/// A person with one account for the whole hub. Has at most one role in each app, and one set of sign-in details.
/// </summary>
public sealed class User : AuditableEntity
{
    /// <summary>The maximum length of first name, last name and username.</summary>
    public const int MaxNameLength = 50;

    /// <summary>The maximum length of an email address (the standard maximum).</summary>
    public const int MaxEmailLength = 254;

    private readonly List<UserAppRole> _roles = [];

    private User(Guid id, string firstName, string lastName, string email, string username, UserDetails details)
    {
        Id = id;
        FirstName = firstName;
        LastName = lastName;
        Email = email;
        Username = username;
        IsActive = true;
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

    /// <summary>The key, a time-ordered (version 7) GUID for a new account. It never changes, because the apps store it.</summary>
    public Guid Id { get; private set; }

    /// <summary>First name, at most 50 characters.</summary>
    public string FirstName { get; private set; }

    /// <summary>Last name, at most 50 characters.</summary>
    public string LastName { get; private set; }

    /// <summary>Email, at most 254 characters; unique ignoring letter case.</summary>
    public string Email { get; private set; }

    /// <summary>Username, at most 50 characters; unique ignoring letter case.</summary>
    public string Username { get; private set; }

    /// <summary>
    /// Whether the account is turned on. Someone whose account is off can't sign in or renew a session, but keeps their
    /// roles for when it is turned on again.
    /// </summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// The person's role in each app, at most one per app. EF Core fills it when the user is loaded with
    /// <c>Include(u => u.Roles)</c>; without that, it looks as if they had none.
    /// </summary>
    public IReadOnlyList<UserAppRole> Roles => _roles;

    /// <summary>The sign-in details (password hash).</summary>
    public UserDetails Details { get; private set; }

    /// <summary>Consecutive failed sign-ins (and wrong current passwords) since the last success or lockout.</summary>
    public int FailedSignInCount { get; private set; }

    /// <summary>When set and in the future, sign-in is refused.</summary>
    public DateTimeOffset? LockoutEndsAt { get; private set; }

    /// <summary>
    /// Creates a user without roles, with the account turned on. Inputs are trimmed. Duplicate email or username is
    /// detected by the database, because it depends on other rows.
    /// </summary>
    /// <param name="firstName">Required, at most 50 characters.</param>
    /// <param name="lastName">Required, at most 50 characters.</param>
    /// <param name="email">Required, contains @, at most 254 characters.</param>
    /// <param name="username">Required, at most 50 characters.</param>
    /// <param name="passwordHash">An already-hashed password. Never plain text.</param>
    /// <returns>The new user, or the first validation error.</returns>
    public static Result<User> Create(
        string firstName,
        string lastName,
        string email,
        string username,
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
        return Result.Success(new User(id, firstName, lastName, email, username, new UserDetails(id, passwordHash)));
    }

    /// <summary>
    /// Gives the person a role. It replaces the role they had in the same app, if any. Only a role that exists for an app
    /// can be given, because an <see cref="AppRole"/> always comes from its app.
    /// </summary>
    /// <param name="role">The role, which also says in which app.</param>
    public void GiveRole(AppRole role)
    {
        UserAppRole? current = FindRole(role.AppCode);
        if (current is null)
        {
            _roles.Add(new UserAppRole(Id, role));
        }
        else
        {
            current.ChangeTo(role);
        }
    }

    /// <summary>Takes away the person's role in one app, and with it their access to that app.</summary>
    /// <param name="appCode">The app's code, for example <c>conference</c>.</param>
    /// <returns>Whether they had a role there.</returns>
    public bool RemoveRole(string appCode) => FindRole(appCode) is UserAppRole role && _roles.Remove(role);

    /// <summary>The person's role in one app.</summary>
    /// <param name="appCode">The app's code, for example <c>conference</c>.</param>
    /// <returns>The role's name, or <see langword="null"/> when they have none, which means no access to that app.</returns>
    public string? RoleIn(string appCode) => FindRole(appCode)?.RoleName;

    /// <summary>Whether the person has the role of hub admin. Their account may still be turned off.</summary>
    public bool IsHubAdmin => RoleIn(App.HubCode) == AppRole.HubAdmin;

    /// <summary>Turns the account off. It keeps its roles, for when it is turned on again.</summary>
    /// <remarks>
    /// The caller also ends the sessions and cancels the reset codes, because those are stored apart from the account. For
    /// a hub admin, <see cref="HubAdminRule"/> comes first.
    /// </remarks>
    public void TurnOff() => IsActive = false;

    /// <summary>Turns the account on, with the roles it had.</summary>
    public void TurnOn() => IsActive = true;

    /// <summary>Whether the person may sign in at <paramref name="now"/>: the account is turned on and not locked.</summary>
    /// <param name="now">The current time.</param>
    /// <returns><see langword="true"/> when the right password would let them in.</returns>
    /// <remarks>
    /// Renewing a session only needs <see cref="IsActive"/>: a lockout stops new sign-ins, not sessions that are open.
    /// </remarks>
    public bool CanSignIn(DateTimeOffset now) => IsActive && !IsLockedOut(now);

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

    /// <summary>Whether too many failed attempts block sign-in at <paramref name="now"/>.</summary>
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

    private UserAppRole? FindRole(string appCode) =>
        _roles.Find(role => string.Equals(role.AppCode, appCode, StringComparison.Ordinal));

    private static Error? Required(string value, Error error) => string.IsNullOrWhiteSpace(value) ? error : null;

    private static Error? MaxLength(string value, int max, Error error) => value.Length > max ? error : null;
}
