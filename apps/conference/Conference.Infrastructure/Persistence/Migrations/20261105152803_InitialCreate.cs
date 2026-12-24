using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Conference.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "reference");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:case_insensitive", "und-u-ks-level2,und-u-ks-level2,icu,False");

            migrationBuilder.CreateTable(
                name: "Access",
                schema: "reference",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Description = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Access", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QuestionStatus",
                schema: "reference",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Description = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionStatus", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "reference",
                table: "Access",
                columns: new[] { "Id", "CreatedBy", "CreatedDate", "Description", "UpdatedBy", "UpdatedDate" },
                values: new object[,]
                {
                    { 1, new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Admin", new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { 2, new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Host", new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { 3, new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Guest", new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.InsertData(
                schema: "reference",
                table: "QuestionStatus",
                columns: new[] { "Id", "CreatedBy", "CreatedDate", "Description", "UpdatedBy", "UpdatedDate" },
                values: new object[,]
                {
                    { 1, new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Waiting", new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { 2, new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc), "In Queue", new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { 3, new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Done", new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { 4, new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Rejected", new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Access_Description",
                schema: "reference",
                table: "Access",
                column: "Description",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuestionStatus_Description",
                schema: "reference",
                table: "QuestionStatus",
                column: "Description",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Access",
                schema: "reference");

            migrationBuilder.DropTable(
                name: "QuestionStatus",
                schema: "reference");
        }
    }
}
