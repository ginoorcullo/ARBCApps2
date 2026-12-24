using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>Counts saves; can be told to fail the next save with a given error.</summary>
public sealed class FakeUnitOfWork : IUnitOfWork
{
    /// <summary>How many times SaveChangesAsync was called.</summary>
    public int SaveCount { get; private set; }

    /// <summary>When set, every save returns this failure.</summary>
    public Error? FailWith { get; set; }

    /// <inheritdoc />
    public Task<Result> SaveChangesAsync(CancellationToken cancellationToken)
    {
        SaveCount++;
        return Task.FromResult(FailWith is null ? Result.Success() : Result.Failure(FailWith));
    }
}
