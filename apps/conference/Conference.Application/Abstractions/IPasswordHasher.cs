namespace Conference.Application.Abstractions;

/// <summary>
/// Turns passwords into one-way hashes and checks them (FR-009).
/// </summary>
public interface IPasswordHasher
{
    /// <summary>Hashes a password with a random salt.</summary>
    /// <param name="password">The plain-text password.</param>
    /// <returns>A hash that is safe to store.</returns>
    string Hash(string password);

    /// <summary>Checks a password against a stored hash.</summary>
    /// <param name="hashedPassword">The stored hash.</param>
    /// <param name="providedPassword">The password to check.</param>
    /// <returns><see langword="true"/> when the password matches.</returns>
    bool Verify(string hashedPassword, string providedPassword);
}
