namespace Conference.Domain.Users;

/// <summary>
/// The password rules (FR-005): a length range and nothing else, following current NIST guidance.
/// </summary>
public static class PasswordRules
{
    /// <summary>The shortest allowed password.</summary>
    public const int MinLength = 8;

    /// <summary>The longest allowed password. Also stops very long input before it reaches the slow hash.</summary>
    public const int MaxLength = 128;
}
