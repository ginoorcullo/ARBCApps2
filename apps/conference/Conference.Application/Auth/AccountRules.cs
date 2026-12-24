using Conference.Domain.Users;
using FluentValidation;

namespace Conference.Application.Auth;

/// <summary>
/// The account field rules shared by signup and seed-admin, so both report the same problems (FR-001, FR-005).
/// Lengths are checked on the trimmed value, as the Domain stores it.
/// </summary>
internal static class AccountRules
{
    /// <summary>
    /// The longest refresh token or reset code accepted. Real ones are 43 characters; the cap refuses oversize
    /// input before any hashing or lookup (contracts/auth-api.md).
    /// </summary>
    public const int MaxSecretLength = 100;

    /// <summary>A refresh token or reset code sent back by the client: required, at most 100 characters.</summary>
    /// <typeparam name="T">The command type.</typeparam>
    /// <param name="rule">The rule builder.</param>
    /// <returns>The rule builder.</returns>
    public static IRuleBuilderOptions<T, string> ValidSecret<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(MaxSecretLength);

    /// <summary>Required, at most 50 characters after trimming.</summary>
    /// <typeparam name="T">The command type.</typeparam>
    /// <param name="rule">The rule builder.</param>
    /// <returns>The rule builder.</returns>
    public static IRuleBuilderOptions<T, string> ValidName<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("{PropertyName} is required.")
            .Must(value => (value ?? string.Empty).Trim().Length <= User.MaxNameLength)
            .WithMessage($"{{PropertyName}} must be at most {User.MaxNameLength} characters.");

    /// <summary>Required, contains @, at most 254 characters after trimming.</summary>
    /// <typeparam name="T">The command type.</typeparam>
    /// <param name="rule">The rule builder.</param>
    /// <returns>The rule builder.</returns>
    public static IRuleBuilderOptions<T, string> ValidEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(value => !string.IsNullOrWhiteSpace(value)).WithMessage("Email is required.")
            .Must(value => (value ?? string.Empty).Contains('@')).WithMessage("Email must be a valid email address.")
            .Must(value => (value ?? string.Empty).Trim().Length <= User.MaxEmailLength)
            .WithMessage($"Email must be at most {User.MaxEmailLength} characters.");

    /// <summary>8 to 128 characters, kept exactly as typed (FR-005).</summary>
    /// <typeparam name="T">The command type.</typeparam>
    /// <param name="rule">The rule builder.</param>
    /// <returns>The rule builder.</returns>
    public static IRuleBuilderOptions<T, string> ValidPassword<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotNull().Length(PasswordRules.MinLength, PasswordRules.MaxLength)
            .WithMessage($"Password must be {PasswordRules.MinLength} to {PasswordRules.MaxLength} characters.");
}
