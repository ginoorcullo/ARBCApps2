using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conference.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Empty on purpose. Identity owns the accounts now, so Conference's code no longer knows these tables, and EF Core
    /// generated a migration that drops them. They must stay: the old service still signs people in with them, and the
    /// accounts are copied to identity at cutover (identity feature 001, FR-033 and research R8).
    /// <para>
    /// Only EF Core's record of the model changes here. Left behind in the database are <c>users.User</c>,
    /// <c>users.UserDetails</c>, <c>users.RefreshToken</c>, <c>users.PasswordResetCode</c>, <c>reference.Access</c> and the
    /// <c>case_insensitive</c> collation. The migration that removes them later must be written by hand, because EF Core no
    /// longer knows that they exist.
    /// </para>
    /// </summary>
    public partial class StopUsingUserTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
