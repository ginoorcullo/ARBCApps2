using Conference.Domain.Common;

namespace Conference.Domain.Users;

/// <summary>
/// A one-time code that lets a user set a new password without the old one (FR-022 to FR-026). Only a hash of the
/// code is stored. A newer code cancels the older unused ones, and each code works once, before it expires.
/// </summary>
public sealed class PasswordResetCode : AuditableEntity
{
    private PasswordResetCode(Guid id, Guid userId, string codeHash, DateTimeOffset expiresAt)
    {
        Id = id;
        UserId = userId;
        CodeHash = codeHash;
        ExpiresAt = expiresAt;
    }

    // For EF Core, which loads rows through this constructor.
    private PasswordResetCode()
    {
        CodeHash = string.Empty;
    }

    /// <summary>A time-ordered (version 7) GUID.</summary>
    public Guid Id { get; private set; }

    /// <summary>The user whose password the code resets.</summary>
    public Guid UserId { get; private set; }

    /// <summary>The SHA-256 hash (64 lowercase hex characters) of the code. Never the code itself.</summary>
    public string CodeHash { get; private set; }

    /// <summary>When the code stops working.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>When the code was used to reset the password.</summary>
    public DateTimeOffset? UsedAt { get; private set; }

    /// <summary>When a newer code replaced this one.</summary>
    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>Creates a new, usable code.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="codeHash">The hash of the plain code.</param>
    /// <param name="expiresAt">When the code stops working.</param>
    /// <returns>The code.</returns>
    public static PasswordResetCode Issue(Guid userId, string codeHash, DateTimeOffset expiresAt) =>
        new(Guid.CreateVersion7(), userId, codeHash, expiresAt);

    /// <summary>Whether the code can reset the password at <paramref name="now"/>.</summary>
    /// <param name="now">The current time.</param>
    /// <returns><see langword="true"/> when it is unused, not cancelled and not expired.</returns>
    public bool IsUsable(DateTimeOffset now) => UsedAt is null && CancelledAt is null && now < ExpiresAt;

    /// <summary>Uses the code up.</summary>
    /// <param name="now">The current time.</param>
    /// <returns>Success, or <see cref="AuthErrors.InvalidResetCode"/> when the code is not usable.</returns>
    public Result Use(DateTimeOffset now)
    {
        if (!IsUsable(now))
        {
            return Result.Failure(AuthErrors.InvalidResetCode);
        }

        UsedAt = now;
        return Result.Success();
    }

    /// <summary>Cancels the code because a newer one was requested. A used code stays used; a second call keeps the first time.</summary>
    /// <param name="now">The current time.</param>
    public void Cancel(DateTimeOffset now)
    {
        if (UsedAt is null)
        {
            CancelledAt ??= now;
        }
    }
}
