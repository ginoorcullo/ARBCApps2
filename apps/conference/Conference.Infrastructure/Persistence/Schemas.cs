namespace Conference.Infrastructure.Persistence;

/// <summary>PostgreSQL schema names used by the model.</summary>
internal static class Schemas
{
    public const string Reference = "reference";

    // Not "user": that is a reserved word in PostgreSQL (research R14).
    public const string Users = "users";

    public const string Question = "question";
}
