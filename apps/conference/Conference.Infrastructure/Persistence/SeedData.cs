namespace Conference.Infrastructure.Persistence;

/// <summary>Constant values for seeded rows.</summary>
internal static class SeedData
{
    // Must stay constant: a changing value like DateTime.UtcNow would make EF see a model change, and generate a
    // new re-seeding migration, every time (research R8).
    public static readonly DateTime SeedDate = new(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc);
}
