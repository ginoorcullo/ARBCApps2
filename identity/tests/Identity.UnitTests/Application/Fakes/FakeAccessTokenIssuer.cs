using Identity.Application.Abstractions;
using Identity.Domain.Accounts;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>
/// Returns readable tokens "access:&lt;userId&gt;:&lt;sessionId&gt;:&lt;app&gt;=&lt;role&gt;", with the last part once per role,
/// valid 15 minutes.
/// </summary>
/// <param name="time">The clock.</param>
public sealed class FakeAccessTokenIssuer(TimeProvider time) : IAccessTokenIssuer
{
    /// <inheritdoc />
    public AccessToken Issue(User user, Guid sessionId) =>
        new(
            string.Join(':', ["access", $"{user.Id}", $"{sessionId}", .. user.Roles.Select(role => $"{role.AppCode}={role.RoleName}")]),
            time.GetUtcNow().AddMinutes(15));
}
