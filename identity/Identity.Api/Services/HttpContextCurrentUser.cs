using System.Security.Claims;
using Identity.Application.Abstractions;
using Shared.Domain;

namespace Identity.Api.Services;

/// <summary>
/// Reads the signed-in user from the current request's access token. With no request or no signed-in user (login, the
/// <c>first-hub-admin</c> command), it reports the system identity.
/// </summary>
/// <param name="httpContextAccessor">Gives access to the current request, if any.</param>
public sealed class HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    /// <inheritdoc />
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    /// <inheritdoc />
    public Guid UserId => IsAuthenticated && ReadGuid(HubClaims.Subject) is Guid id ? id : SystemIdentity.Id;

    /// <inheritdoc />
    public Guid? SessionId => IsAuthenticated ? ReadGuid(HubClaims.SessionId) : null;

    /// <inheritdoc />
    public string? RoleIn(string appCode) =>
        IsAuthenticated ? Principal?.FindFirst(HubClaims.RoleFor(appCode))?.Value : null;

    private Guid? ReadGuid(string claimType) =>
        Guid.TryParse(Principal?.FindFirst(claimType)?.Value, out Guid value) ? value : null;
}
