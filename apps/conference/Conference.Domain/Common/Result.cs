namespace Conference.Domain.Common;

/// <summary>
/// The outcome of an operation that can fail in an expected way. Use it instead of throwing for validation,
/// not-found, and conflict cases.
/// </summary>
public class Result
{
    /// <summary>Creates a result. A success must carry <see cref="Error.None"/>; a failure must carry a real error.</summary>
    /// <param name="isSuccess">Whether the operation succeeded.</param>
    /// <param name="error">The error for a failure, or <see cref="Error.None"/> for a success.</param>
    /// <exception cref="InvalidOperationException">The success flag and the error disagree.</exception>
    protected Result(bool isSuccess, Error error)
    {
        if (isSuccess && error != Error.None)
        {
            throw new InvalidOperationException("A successful result cannot carry an error.");
        }

        if (!isSuccess && error == Error.None)
        {
            throw new InvalidOperationException("A failed result must carry an error.");
        }

        IsSuccess = isSuccess;
        Error = error;
    }

    /// <summary>Whether the operation succeeded.</summary>
    public bool IsSuccess { get; }

    /// <summary>Whether the operation failed.</summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>The failure reason, or <see cref="Error.None"/> on success.</summary>
    public Error Error { get; }

    /// <summary>Creates a successful result.</summary>
    /// <returns>A success.</returns>
    public static Result Success() => new(true, Error.None);

    /// <summary>Creates a failed result.</summary>
    /// <param name="error">Why it failed.</param>
    /// <returns>A failure.</returns>
    public static Result Failure(Error error) => new(false, error);

    /// <summary>Creates a successful result carrying a value.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>A success with <paramref name="value"/>.</returns>
    public static Result<T> Success<T>(T value) => new(value, true, Error.None);

    /// <summary>Creates a failed result for an operation that would have returned a value.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="error">Why it failed.</param>
    /// <returns>A failure.</returns>
    public static Result<T> Failure<T>(Error error) => new(default, false, error);
}

/// <summary>
/// The outcome of an operation that returns a value on success.
/// </summary>
/// <typeparam name="T">The value type.</typeparam>
public sealed class Result<T> : Result
{
    private readonly T? _value;

    internal Result(T? value, bool isSuccess, Error error)
        : base(isSuccess, error)
    {
        _value = value;
    }

    /// <summary>The value of a successful result.</summary>
    /// <exception cref="InvalidOperationException">The result is a failure.</exception>
    public T Value => IsSuccess
        // A success is only ever created through Success<T>(value), so the value was supplied.
        ? _value!
        : throw new InvalidOperationException($"Cannot read the value of a failed result ({Error.Code}).");
}
