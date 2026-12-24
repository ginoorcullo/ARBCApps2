namespace Conference.Domain.Common;

/// <summary>
/// Describes why an operation failed in an expected way (validation, not found, conflict).
/// </summary>
/// <param name="Code">A stable, machine-readable code, for example <c>Question.TextRequired</c>.</param>
/// <param name="Message">A human-readable explanation.</param>
/// <param name="Type">The kind of failure; the API maps it to a response status. Defaults to <see cref="ErrorType.Validation"/>.</param>
public sealed record Error(string Code, string Message, ErrorType Type = ErrorType.Validation)
{
    /// <summary>The code of a failure that lists problems per field.</summary>
    public const string ValidationFailedCode = "Validation.Failed";

    /// <summary>The absence of an error, used by successful results.</summary>
    public static readonly Error None = new(string.Empty, string.Empty);

    /// <summary>
    /// Problems per field (field name → messages), for validation failures that report every field at once.
    /// <see langword="null"/> for other errors.
    /// </summary>
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; init; }

    /// <summary>Creates a validation failure that lists every invalid field.</summary>
    /// <param name="fieldErrors">Field name → messages.</param>
    /// <returns>An error with code <see cref="ValidationFailedCode"/>.</returns>
    public static Error Validation(IReadOnlyDictionary<string, string[]> fieldErrors) =>
        new(ValidationFailedCode, "One or more fields are invalid.") { FieldErrors = fieldErrors };
}
