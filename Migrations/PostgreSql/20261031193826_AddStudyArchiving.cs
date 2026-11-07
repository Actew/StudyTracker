using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudyTracker.API.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddStudyArchiving : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Studies_Categories_CategoryId",
                table: "Studies");

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Studies",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddForeignKey(
                name: "FK_Studies_Categories_CategoryId",
                table: "Studies",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Studies_Categories_CategoryId",
                table: "Studies");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Studies");

            migrationBuilder.AddForeignKey(
                name: "FK_Studies_Categories_CategoryId",
                table: "Studies",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
