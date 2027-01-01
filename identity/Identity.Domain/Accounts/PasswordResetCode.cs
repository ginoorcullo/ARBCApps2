using Shared.Domain;

namespace Identity.Domain.Accounts;

/// <summary>
/// A one-time code that lets a user set a new password without the old one. Only a hash of the code is stored. A newer
/// code cancels the older unused ones, and each code works once, before it expires.
/// </summary>
public sealed class PasswordResetCode : AuditableEntity
{
    private PasswordResetCode(Guid id, Guid userId, string codeHash, DateTimeOffset expiresAt, bool requestedByAdmin)
    {
        Id = id;
        UserId = userId;
        CodeHash = codeHash;
        ExpiresAt = expiresAt;
        RequestedByAdmin = requestedByAdmin;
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

    /// <summary>
    /// Whether a hub admin created the code. If not, the person asked for it themselves, and it counts toward the hourly
    /// limit. Which hub admin it was is in <see cref="AuditableEntity.CreatedBy"/>.
    /// </summary>
    public bool RequestedByAdmin { get; private set; }

    /// <summary>When the code was used to reset the password.</summary>
    public DateTimeOffset? UsedAt { get; private set; }

    /// <summary>When a newer code replaced this one.</summary>
    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>Creates a new, usable code.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="codeHash">The hash of the plain code.</param>
    /// <param name="expiresAt">When the code stops working.</param>
    /// <param name="requestedByAdmin">Whether a hub admin creates it, instead of the person asking for it.</param>
    /// <returns>The code.</returns>
    public static PasswordResetCode Issue(
        Guid userId,
        string codeHash,
        DateTimeOffset expiresAt,
        bool requestedByAdmin) =>
        new(Guid.CreateVersion7(), userId, codeHash, expiresAt, requestedByAdmin);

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

    /// <summary>Cancels the code because a newer one was created. A used code stays used; a second call keeps the first time.</summary>
    /// <param name="now">The current time.</param>
    public void Cancel(DateTimeOffset now)
    {
        if (UsedAt is null)
        {
            CancelledAt ??= now;
        }
    }
}
