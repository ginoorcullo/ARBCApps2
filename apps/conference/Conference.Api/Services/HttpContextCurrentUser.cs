using System.Security.Claims;
using Conference.Application.Abstractions;
using Conference.Domain.Common;
using Conference.Domain.References;

namespace Conference.Api.Services;

/// <summary>
/// Reads the signed-in user from the current request's access-token claims (<c>sub</c>, <c>sid</c>, <c>role</c>). With no
/// request or no signed-in user (login, seed-admin command), it reports the system identity (research R11).
/// </summary>
/// <param name="httpContextAccessor">Gives access to the current request, if any.</param>
public sealed class HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    /// <inheritdoc />
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    /// <inheritdoc />
    public Guid UserId => IsAuthenticated && ReadGuid("sub") is Guid id ? id : SystemIdentity.Id;

    /// <inheritdoc />
    public Guid? SessionId => IsAuthenticated ? ReadGuid("sid") : null;

    /// <inheritdoc />
    /// <remarks>
    /// Matches the <c>role</c> claim by exact enum name only (the issuer writes <c>AccessId.ToString()</c>).
    /// <see cref="Enum.TryParse{TEnum}(string, out TEnum)"/> would also accept "2", letting a number pick a level
    /// (research R5).
    /// </remarks>
    public AccessId? AccessLevel
    {
        get
        {
            string? role = IsAuthenticated ? Principal?.FindFirst("role")?.Value : null;
            foreach (AccessId level in Enum.GetValues<AccessId>())
            {
                if (string.Equals(level.ToString(), role, StringComparison.Ordinal))
                {
                    return level;
                }
            }

            return null;
        }
    }

    private Guid? ReadGuid(string claimType) =>
        Guid.TryParse(Principal?.FindFirst(claimType)?.Value, out Guid value) ? value : null;
}
