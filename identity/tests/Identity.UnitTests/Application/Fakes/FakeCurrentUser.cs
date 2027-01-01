using Identity.Application.Abstractions;
using Shared.Domain;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>A current user the test sets directly. Starts as "nobody signed in".</summary>
public sealed class FakeCurrentUser : ICurrentUser
{
    /// <inheritdoc />
    public Guid UserId { get; set; } = SystemIdentity.Id;

    /// <inheritdoc />
    public bool IsAuthenticated { get; set; }

    /// <inheritdoc />
    public Guid? SessionId { get; set; }

    /// <summary>Their roles by app code, as in the access token.</summary>
    public Dictionary<string, string> Roles { get; } = [];

    /// <inheritdoc />
    public string? RoleIn(string appCode) => Roles.GetValueOrDefault(appCode);

    /// <summary>Signs a user in for the test.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="sessionId">Their session.</param>
    public void SignIn(Guid userId, Guid sessionId)
    {
        UserId = userId;
        SessionId = sessionId;
        IsAuthenticated = true;
    }
}
