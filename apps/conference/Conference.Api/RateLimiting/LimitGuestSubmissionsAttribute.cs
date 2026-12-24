namespace Conference.Api.RateLimiting;

/// <summary>
/// Marks an endpoint for the guest submission limits (feature 007, research R4). Endpoints without it are never
/// limited by <see cref="QuestionSubmitLimiter"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class LimitGuestSubmissionsAttribute : Attribute;
