using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Conference.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuestionQueue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QuestionQueue",
                schema: "question",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    QuestionPoolId = table.Column<int>(type: "integer", nullable: false),
                    Priority = table.Column<int>(type: "integer", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionQueue", x => x.Id);
                    table.CheckConstraint("CK_QuestionQueue_PriorityMatchesActive", "(\"IsActive\" AND \"Priority\" IS NOT NULL AND \"Priority\" > 0) OR (NOT \"IsActive\" AND \"Priority\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_QuestionQueue_QuestionPool_QuestionPoolId",
                        column: x => x.QuestionPoolId,
                        principalSchema: "question",
                        principalTable: "QuestionPool",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionQueue_Priority_Active",
                schema: "question",
                table: "QuestionQueue",
                column: "Priority",
                unique: true,
                filter: "\"IsActive\"");

            migrationBuilder.CreateIndex(
                name: "IX_QuestionQueue_QuestionPoolId_Active",
                schema: "question",
                table: "QuestionQueue",
                column: "QuestionPoolId",
                unique: true,
                filter: "\"IsActive\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuestionQueue",
                schema: "question");
        }
    }
}
