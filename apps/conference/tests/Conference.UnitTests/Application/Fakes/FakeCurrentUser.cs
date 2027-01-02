using Conference.Application.Abstractions;
using Conference.Domain.References;
using Shared.Domain;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>A current user the test sets directly. Starts as "nobody signed in".</summary>
public sealed class FakeCurrentUser : ICurrentUser
{
    /// <inheritdoc />
    public Guid UserId { get; set; } = SystemIdentity.Id;

    /// <inheritdoc />
    public bool IsAuthenticated { get; set; }

    /// <inheritdoc />
    public Guid? SessionId { get; set; }

    /// <inheritdoc />
    public AccessId? AccessLevel { get; set; }

    /// <inheritdoc />
    public string? Name { get; set; }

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
