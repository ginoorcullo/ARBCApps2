using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Conference.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCoHostAndSpeakerAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                schema: "reference",
                table: "Access",
                columns: new[] { "Id", "CreatedBy", "CreatedDate", "Description", "UpdatedBy", "UpdatedDate" },
                values: new object[,]
                {
                    { 4, new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Co-Host", new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { 5, new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc), "Speaker", new Guid("00000000-0000-0000-0000-000000000001"), new DateTime(2026, 11, 5, 0, 0, 0, 0, DateTimeKind.Utc) }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "reference",
                table: "Access",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                schema: "reference",
                table: "Access",
                keyColumn: "Id",
                keyValue: 5);
        }
    }
}
