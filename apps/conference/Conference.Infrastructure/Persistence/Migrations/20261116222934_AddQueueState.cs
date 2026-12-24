using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conference.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQueueState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_QuestionQueue_Priority_Active",
                schema: "question",
                table: "QuestionQueue");

            // Same uniqueness as the dropped index, but checked at commit, so queue positions can shift inside one
            // save (research R2). EF Core can't model exclusion constraints, hence raw SQL.
            migrationBuilder.Sql(
                """
                ALTER TABLE question."QuestionQueue"
                    ADD CONSTRAINT "EX_QuestionQueue_Priority_Active"
                    EXCLUDE USING btree ("Priority" WITH =) WHERE ("IsActive")
                    DEFERRABLE INITIALLY DEFERRED;
                """);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                schema: "question",
                table: "QuestionPool",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateTable(
                name: "QueueState",
                schema: "question",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    IsDisplayLive = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QueueState", x => x.Id);
                    table.CheckConstraint("CK_QueueState_Single", "\"Id\" = 1");
                    table.CheckConstraint("CK_QueueState_VersionNotNegative", "\"Version\" >= 0");
                });

            migrationBuilder.InsertData(
                schema: "question",
                table: "QueueState",
                columns: new[] { "Id", "CreatedBy", "CreatedDate", "IsDisplayLive", "UpdatedBy", "UpdatedDate", "Version" },
                values: new object[] { 1, new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc), false, new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc), 0 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QueueState",
                schema: "question");

            migrationBuilder.DropColumn(
                name: "xmin",
                schema: "question",
                table: "QuestionPool");

            migrationBuilder.Sql("""ALTER TABLE question."QuestionQueue" DROP CONSTRAINT "EX_QuestionQueue_Priority_Active";""");

            migrationBuilder.CreateIndex(
                name: "IX_QuestionQueue_Priority_Active",
                schema: "question",
                table: "QuestionQueue",
                column: "Priority",
                unique: true,
                filter: "\"IsActive\"");
        }
    }
}
