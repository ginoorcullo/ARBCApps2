using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Conference.Api.Http;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Conference.Api.RateLimiting;

/// <summary>
/// The flood limit on guest question submissions (feature 007, research R4–R7, contracts/question-submit-limits.md).
/// Two sliding-window limits must both allow a send: one per guest (<c>X-Guest-Id</c> within one network) and one
/// per network. Only endpoints marked with <see cref="LimitGuestSubmissionsAttribute"/> are limited.
/// </summary>
public static class QuestionSubmitLimiter
{
    /// <summary>The request header that carries the guest's random id.</summary>
    public const string GuestIdHeader = "X-Guest-Id";

    /// <summary>The network key used when the request has no client address (for example the in-memory test server).</summary>
    public const string UnknownNetwork = "unknown";

    private const string NoLimitPartition = "not-limited";

    private const int SegmentsPerWindow = 6;

    private const string LoggerName = "Conference.Api.RateLimiting.QuestionSubmitLimiter";

    /// <summary>
    /// Registers the rate limiter with the two chained limits, built from the validated
    /// <see cref="QuestionSubmitLimitOptions"/>. Pair it with <c>app.UseRateLimiter()</c>, after <c>UseCors</c>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddQuestionSubmitLimiter(this IServiceCollection services)
    {
        services.AddRateLimiter(_ => { });
        services.AddOptions<RateLimiterOptions>()
            .Configure<IOptions<QuestionSubmitLimitOptions>>((options, limits) => Configure(options, limits.Value));

        return services;
    }

    /// <summary>
    /// The network a client address belongs to: the whole address for IPv4, the first 64 bits for IPv6, or
    /// <see cref="UnknownNetwork"/> when there is none.
    /// </summary>
    /// <param name="address">The client address, after forwarded headers.</param>
    /// <returns>A key such as <c>203.0.113.10</c> or <c>2001:db8:1:1::/64</c>.</returns>
    public static string NetworkKey(IPAddress? address)
    {
        if (address is null)
        {
            return UnknownNetwork;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        // A phone network usually hands one device a whole /64. Counting single IPv6 addresses would let one device
        // rotate through billions of them, so the network is the /64 prefix.
        byte[] bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return $"{new IPAddress(bytes)}/64";
    }

    /// <summary>
    /// The guest a request belongs to: its <c>X-Guest-Id</c> within its network. A missing id, or one that isn't a
    /// GUID, falls into that network's shared "no id" guest, which has the same strict limit.
    /// </summary>
    /// <param name="networkKey">The key from <see cref="NetworkKey"/>.</param>
    /// <param name="headerValue">The <c>X-Guest-Id</c> header value, if any.</param>
    /// <returns>A key such as <c>203.0.113.10|1f0c…</c> or <c>203.0.113.10|none</c>.</returns>
    public static string GuestKey(string networkKey, string? headerValue) =>
        Guid.TryParse(headerValue, out Guid guestId)
            ? $"{networkKey}|{guestId:N}"
            : $"{networkKey}|none";

    private static void Configure(RateLimiterOptions options, QuestionSubmitLimitOptions limits)
    {
        TimeSpan window = TimeSpan.FromSeconds(limits.WindowSeconds);

        PartitionedRateLimiter<HttpContext> perGuest = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            IsLimited(context)
                ? RateLimitPartition.GetSlidingWindowLimiter(
                    GuestKey(NetworkKey(context.Connection.RemoteIpAddress), context.Request.Headers[GuestIdHeader].ToString()),
                    _ => WindowOptions(limits.PerGuestPermitLimit, window))
                : RateLimitPartition.GetNoLimiter(NoLimitPartition));

        PartitionedRateLimiter<HttpContext> perNetwork = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            IsLimited(context)
                ? RateLimitPartition.GetSlidingWindowLimiter(
                    NetworkKey(context.Connection.RemoteIpAddress),
                    _ => WindowOptions(limits.PerNetworkPermitLimit, window))
                : RateLimitPartition.GetNoLimiter(NoLimitPartition));

        // Two keys must both allow the send, and a named policy can only return one partition, so the two limits are
        // chained as the global limiter. Keep the order guest → network: a send the guest limit refuses never reaches
        // the network limit, so one flooder with a fixed id can't use up the ceiling everyone on that network shares
        // (contract "Order").
        options.GlobalLimiter = PartitionedRateLimiter.CreateChained(perGuest, perNetwork);
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        // The sliding-window limiter doesn't report when a slot frees up, so Retry-After falls back to one segment:
        // the soonest the oldest sends can drop out of the window.
        TimeSpan segment = window / SegmentsPerWindow;
        options.OnRejected = (context, cancellationToken) => WriteRejectionAsync(context, segment, cancellationToken);
    }

    private static bool IsLimited(HttpContext context) =>
        context.GetEndpoint()?.Metadata.GetMetadata<LimitGuestSubmissionsAttribute>() is not null;

    private static SlidingWindowRateLimiterOptions WindowOptions(int permitLimit, TimeSpan window) => new()
    {
        PermitLimit = permitLimit,
        Window = window,
        SegmentsPerWindow = SegmentsPerWindow,
        // Refuse at once instead of making the guest wait in a queue.
        QueueLimit = 0,
        AutoReplenishment = true,
    };

    /// <summary>Answers a refused send in the same ProblemDetails shape as <see cref="ResultExtensions.ToProblem"/>.</summary>
    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, TimeSpan fallbackRetryAfter, CancellationToken cancellationToken)
    {
        HttpContext httpContext = context.HttpContext;

        TimeSpan retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan reported)
            ? reported
            : fallbackRetryAfter;
        int seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);

        // No address, guest id or question text in the log (contract "Logging").
        ILogger logger = httpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(LoggerName);
        logger.LogInformation("Guest question submission refused by the flood limit.");

        Error error = QuestionErrors.TooManySubmissions;
        ProblemDetails problem = new()
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = error.Code,
            Detail = error.Message,
        };
        problem.Extensions[ResultExtensions.CodeExtension] = error.Code;
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        await httpContext.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", cancellationToken);
    }
}
