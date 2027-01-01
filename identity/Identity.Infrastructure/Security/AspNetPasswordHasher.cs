using Identity.Application.Abstractions;
using Identity.Domain.Accounts;
using Microsoft.AspNetCore.Identity;

namespace Identity.Infrastructure.Security;

/// <summary>
/// <see cref="IPasswordHasher"/> backed by ASP.NET Core's <see cref="PasswordHasher{TUser}"/>
/// (PBKDF2 with HMAC-SHA512, random salt, versioned format).
/// </summary>
public sealed class AspNetPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<User> _inner = new();

    /// <inheritdoc />
    // The default PasswordHasher ignores its user argument, so passing null is safe.
    public string Hash(string password) => _inner.HashPassword(null!, password);

    /// <inheritdoc />
    public bool Verify(string hashedPassword, string providedPassword) =>
        // The default PasswordHasher ignores its user argument, so passing null is safe.
        _inner.VerifyHashedPassword(null!, hashedPassword, providedPassword)
            is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
}
