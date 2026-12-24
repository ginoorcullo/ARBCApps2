namespace Conference.Domain.References;

/// <summary>
/// What each access level may do (feature 015, research R2; presentations from feature 016). The API builds its
/// authorization policies from these lists, and handlers ask the same methods, so the rule is written once.
/// </summary>
/// <remarks>
/// Every queue manager is also a pool sifter (FR-004). Speaker is only in <see cref="Presenters"/>, never in a question
/// list (feature 016, FR-003). Guest is in no list.
/// </remarks>
public static class AccessPermissions
{
    /// <summary>
    /// The levels that may see the pool, the queue, the history and the display switch, receive live updates, and
    /// queue or reject a Waiting question (FR-005 to FR-009).
    /// </summary>
    public static readonly IReadOnlyList<AccessId> PoolSifters = [AccessId.CoHost, AccessId.Host, AccessId.Admin];

    /// <summary>
    /// The levels that may change the queue and the display: save an order, mark done, send back, reject a queued
    /// question, and turn the display on or off (FR-010).
    /// </summary>
    public static readonly IReadOnlyList<AccessId> QueueManagers = [AccessId.Host, AccessId.Admin];

    /// <summary>The levels that may upload, present and watch presentations (feature 016, FR-004).</summary>
    public static readonly IReadOnlyList<AccessId> Presenters = [AccessId.Speaker, AccessId.Admin];

    /// <summary>Whether a level may sift the pool (<see cref="PoolSifters"/>).</summary>
    /// <param name="level">The caller's level, or <see langword="null"/> when unknown.</param>
    /// <returns><see langword="true"/> for Co-Host, Host and Admin; otherwise <see langword="false"/>.</returns>
    public static bool CanSiftPool(AccessId? level) => level is AccessId known && PoolSifters.Contains(known);

    /// <summary>Whether a level may change the queue and the display (<see cref="QueueManagers"/>).</summary>
    /// <param name="level">The caller's level, or <see langword="null"/> when unknown.</param>
    /// <returns><see langword="true"/> for Host and Admin; otherwise <see langword="false"/>.</returns>
    public static bool CanManageQueue(AccessId? level) => level is AccessId known && QueueManagers.Contains(known);

    /// <summary>Whether a level may present (<see cref="Presenters"/>).</summary>
    /// <param name="level">The caller's level, or <see langword="null"/> when unknown.</param>
    /// <returns><see langword="true"/> for Speaker and Admin; otherwise <see langword="false"/>.</returns>
    public static bool CanPresent(AccessId? level) => level is AccessId known && Presenters.Contains(known);
}
