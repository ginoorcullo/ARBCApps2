using Conference.Application.Abstractions;
using Conference.Domain.References;
using Shared.Domain;

namespace Conference.IntegrationTests.Infrastructure.TestDoubles;

/// <summary>A current user with a fixed id.</summary>
/// <param name="userId">The id to report.</param>
public sealed class TestCurrentUser(Guid userId) : ICurrentUser
{
    /// <inheritdoc />
    public Guid UserId { get; } = userId;

    /// <inheritdoc />
    public bool IsAuthenticated => UserId != SystemIdentity.Id;

    /// <inheritdoc />
    public Guid? SessionId => null;

    /// <inheritdoc />
    public string? Name => null;

    /// <inheritdoc />
    public AccessId? AccessLevel => null;
}
