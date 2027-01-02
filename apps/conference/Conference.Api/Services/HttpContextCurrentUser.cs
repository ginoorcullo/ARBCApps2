using System.Security.Claims;
using Conference.Application.Abstractions;
using Conference.Domain.References;
using Shared.Domain;

namespace Conference.Api.Services;

/// <summary>
/// Reads the signed-in user from the current request's access token, which identity wrote. With no request or no signed-in
/// user (a guest's question), it reports the system identity (research R11).
/// </summary>
/// <param name="httpContextAccessor">Gives access to the current request, if any.</param>
public sealed class HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private static readonly string RoleClaim = HubClaims.RoleFor(HubApp.Code);

    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    /// <inheritdoc />
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    /// <inheritdoc />
    public Guid UserId => IsAuthenticated && ReadGuid(HubClaims.Subject) is Guid id ? id : SystemIdentity.Id;

    /// <inheritdoc />
    public Guid? SessionId => IsAuthenticated ? ReadGuid(HubClaims.SessionId) : null;

    /// <inheritdoc />
    public string? Name => IsAuthenticated ? Principal?.FindFirst(HubClaims.Name)?.Value : null;

    /// <inheritdoc />
    /// <remarks>
    /// Conference's own role only, whatever else the token says about other apps. It must be the exact enum name.
    /// <see cref="Enum.TryParse{TEnum}(string, out TEnum)"/> would also accept "2", letting a number pick a level
    /// (research R5).
    /// </remarks>
    public AccessId? AccessLevel
    {
        get
        {
            string? role = IsAuthenticated ? Principal?.FindFirst(RoleClaim)?.Value : null;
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
