namespace Conference.Application.Abstractions;

/// <summary>
/// Creates random secrets (refresh tokens, reset codes) and the one-way hashes that are stored instead of them
/// (FR-015, FR-026).
/// </summary>
public interface ISecretGenerator
{
    /// <summary>Creates a new random secret and its hash.</summary>
    /// <returns>The plain value (give it to the user, never store it) and its hash (store this).</returns>
    GeneratedSecret Create();

    /// <summary>Hashes a secret presented by a user, so it can be looked up.</summary>
    /// <param name="value">The plain secret.</param>
    /// <returns>The hash, in the same format as <see cref="GeneratedSecret.Hash"/>.</returns>
    string Hash(string value);
}

/// <summary>A new secret and its stored form.</summary>
/// <param name="Value">The plain secret, given to the user once.</param>
/// <param name="Hash">The one-way hash that is stored.</param>
public sealed record GeneratedSecret(string Value, string Hash);
