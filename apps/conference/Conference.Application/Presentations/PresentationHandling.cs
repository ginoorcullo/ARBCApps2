using Conference.Application.Abstractions;
using Conference.Domain.Common;
using Conference.Domain.Presentations;

namespace Conference.Application.Presentations;

/// <summary>What every presentation handler does the same way (feature 016).</summary>
internal static class PresentationHandling
{
    /// <summary>The signed-in user, for the presentation rules.</summary>
    /// <param name="currentUser">The current user.</param>
    /// <returns>The caller.</returns>
    public static PresentationCaller ToCaller(this ICurrentUser currentUser) => new(currentUser.UserId, currentUser.AccessLevel);

    /// <summary>
    /// Tells open screens when the store says something changed, then returns the store's result. The store only asks
    /// for a notification after it accepted a change, or when its clean-up removed something, never for a refusal
    /// (feature 014's rule, research R6).
    /// </summary>
    /// <typeparam name="T">The result's value.</typeparam>
    /// <param name="pending">The store's answer, still on its way.</param>
    /// <param name="notifier">Tells open screens.</param>
    /// <param name="cancellationToken">Passed on to the notifier.</param>
    /// <returns>The store's result.</returns>
    public static async Task<Result<T>> FinishAsync<T>(
        this Task<StoreOutcome<T>> pending,
        IPresentationChangedNotifier notifier,
        CancellationToken cancellationToken)
    {
        StoreOutcome<T> outcome = await pending;
        if (outcome.Notify)
        {
            await notifier.NotifyAsync(outcome.Snapshot, cancellationToken);
        }

        return outcome.Result;
    }

    /// <summary>The same as <see cref="FinishAsync{T}"/>, for a result without a value.</summary>
    /// <param name="pending">The store's answer, still on its way.</param>
    /// <param name="notifier">Tells open screens.</param>
    /// <param name="cancellationToken">Passed on to the notifier.</param>
    /// <returns>Success, or the store's refusal.</returns>
    public static async Task<Result> FinishWithoutValueAsync(
        this Task<StoreOutcome<bool>> pending,
        IPresentationChangedNotifier notifier,
        CancellationToken cancellationToken)
    {
        Result<bool> result = await pending.FinishAsync(notifier, cancellationToken);
        return result.IsSuccess ? Result.Success() : Result.Failure(result.Error);
    }
}
