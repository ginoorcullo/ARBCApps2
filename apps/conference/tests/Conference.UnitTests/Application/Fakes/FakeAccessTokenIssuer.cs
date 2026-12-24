using Conference.Application.Abstractions;
using Conference.Domain.Users;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>Returns readable tokens "access:&lt;userId&gt;:&lt;sessionId&gt;:&lt;role&gt;", valid 15 minutes.</summary>
/// <param name="time">The clock.</param>
public sealed class FakeAccessTokenIssuer(TimeProvider time) : IAccessTokenIssuer
{
    /// <inheritdoc />
    public AccessToken Issue(User user, Guid sessionId) =>
        new($"access:{user.Id}:{sessionId}:{user.AccessId}", time.GetUtcNow().AddMinutes(15));
}
