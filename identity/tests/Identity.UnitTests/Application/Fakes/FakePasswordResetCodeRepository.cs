using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>
/// In-memory reset codes. The real CreatedDate comes from the audit interceptor, which doesn't run against
/// fakes, so this records the clock's time for each added code and counts by that.
/// </summary>
/// <param name="time">The clock read when a code is added.</param>
public sealed class FakePasswordResetCodeRepository(TimeProvider time) : IPasswordResetCodeRepository
{
    private readonly Dictionary<Guid, DateTimeOffset> _createdAt = [];

    /// <summary>The stored codes, in the order they were added.</summary>
    public List<PasswordResetCode> Codes { get; } = [];

    /// <inheritdoc />
    public Task<PasswordResetCode?> GetByHashAsync(string codeHash, CancellationToken cancellationToken) =>
        Task.FromResult(Codes.SingleOrDefault(code => code.CodeHash == codeHash));

    /// <inheritdoc />
    public Task<IReadOnlyList<PasswordResetCode>> GetUsableByUserAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PasswordResetCode>>(
            Codes.Where(code => code.UserId == userId && code.UsedAt is null && code.CancelledAt is null).ToList());

    /// <inheritdoc />
    public Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken) =>
        Task.FromResult(Codes.Count(code => code.UserId == userId && !code.RequestedByAdmin && _createdAt[code.Id] >= since));

    /// <inheritdoc />
    public void Add(PasswordResetCode code)
    {
        Codes.Add(code);
        _createdAt[code.Id] = time.GetUtcNow();
    }
}
