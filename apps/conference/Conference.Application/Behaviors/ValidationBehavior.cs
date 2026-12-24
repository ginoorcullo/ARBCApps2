using System.Collections.Concurrent;
using System.Reflection;
using Conference.Domain.Common;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace Conference.Application.Behaviors;

/// <summary>
/// Runs every FluentValidation validator for a request before its handler. When any rule fails, it returns a
/// failed <see cref="Result"/> listing every invalid field (FR-004) and never calls the handler. It does not throw,
/// because validation failures are expected (Result pattern).
/// </summary>
/// <typeparam name="TRequest">The command or query.</typeparam>
/// <typeparam name="TResponse"><see cref="Result"/> or <see cref="Result{T}"/>.</typeparam>
/// <param name="validators">All validators registered for <typeparamref name="TRequest"/>; often none.</param>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    // One MethodInfo per closed Result<T>, so reflection runs once per response type, not once per request.
    private static readonly ConcurrentDictionary<Type, MethodInfo> FailureFactories = new();

    /// <inheritdoc />
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        IValidator<TRequest>[] all = validators.ToArray();
        if (all.Length == 0)
        {
            return await next(cancellationToken);
        }

        ValidationContext<TRequest> context = new(request);
        List<ValidationFailure> failures = [];
        foreach (IValidator<TRequest> validator in all)
        {
            ValidationResult result = await validator.ValidateAsync(context, cancellationToken);
            failures.AddRange(result.Errors);
        }

        if (failures.Count == 0)
        {
            return await next(cancellationToken);
        }

        return CreateFailure(ToError(failures));
    }

    private static Error ToError(List<ValidationFailure> failures)
    {
        Dictionary<string, string[]> fields = failures
            .GroupBy(failure => ToCamelCase(failure.PropertyName))
            .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray());

        // A single failure carrying one of our own codes ("Area.Name", e.g. Auth.AccessLevelNotAllowed) keeps that
        // code, so the client sees the specific reason. FluentValidation's built-in codes ("NotEmptyValidator")
        // have no dot, so they fall back to Validation.Failed.
        if (failures.Count == 1 && failures[0].ErrorCode?.Contains('.') == true)
        {
            return new Error(failures[0].ErrorCode, failures[0].ErrorMessage) { FieldErrors = fields };
        }

        return Error.Validation(fields);
    }

    private static TResponse CreateFailure(Error error)
    {
        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)Result.Failure(error);
        }

        MethodInfo factory = FailureFactories.GetOrAdd(typeof(TResponse), responseType =>
            typeof(Result)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(method => method.Name == nameof(Result.Failure) && method.IsGenericMethodDefinition)
                .MakeGenericMethod(responseType.GetGenericArguments()[0]));

        // Result<T> is the only other Result type, and Failure<T> always returns a Result<T>, so the cast holds.
        return (TResponse)factory.Invoke(null, [error])!;
    }

    private static string ToCamelCase(string name) =>
        string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name[1..];
}
