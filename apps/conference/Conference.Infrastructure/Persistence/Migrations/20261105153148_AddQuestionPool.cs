using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Conference.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuestionPool : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "question");

            migrationBuilder.CreateTable(
                name: "QuestionPool",
                schema: "question",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Question = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    AskedBy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    QuestionStatusId = table.Column<int>(type: "integer", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    UpdatedDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionPool", x => x.Id);
                    table.CheckConstraint("CK_QuestionPool_QuestionNotBlank", "btrim(\"Question\") <> ''");
                    table.ForeignKey(
                        name: "FK_QuestionPool_QuestionStatus_QuestionStatusId",
                        column: x => x.QuestionStatusId,
                        principalSchema: "reference",
                        principalTable: "QuestionStatus",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionPool_QuestionStatusId",
                schema: "question",
                table: "QuestionPool",
                column: "QuestionStatusId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuestionPool",
                schema: "question");
        }
    }
}
