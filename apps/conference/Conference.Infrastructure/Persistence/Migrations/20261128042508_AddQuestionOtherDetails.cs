using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conference.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuestionOtherDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Feature 013, research R1 and R7: a constant default fills existing rows without rewriting the table,
            // and keeps the previous API version's inserts working (it never names the column). The default stays
            // on the column on purpose.
            migrationBuilder.AddColumn<string>(
                name: "OtherDetails",
                schema: "question",
                table: "QuestionPool",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'::jsonb");

            migrationBuilder.AddCheckConstraint(
                name: "CK_QuestionPool_ChurchLength",
                schema: "question",
                table: "QuestionPool",
                sql: "char_length(coalesce(\"OtherDetails\" ->> 'Church', '')) <= 60");

            migrationBuilder.AddCheckConstraint(
                name: "CK_QuestionPool_OtherDetailsIsObject",
                schema: "question",
                table: "QuestionPool",
                sql: "jsonb_typeof(\"OtherDetails\") = 'object'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_QuestionPool_ChurchLength",
                schema: "question",
                table: "QuestionPool");

            migrationBuilder.DropCheckConstraint(
                name: "CK_QuestionPool_OtherDetailsIsObject",
                schema: "question",
                table: "QuestionPool");

            migrationBuilder.DropColumn(
                name: "OtherDetails",
                schema: "question",
                table: "QuestionPool");
        }
    }
}
