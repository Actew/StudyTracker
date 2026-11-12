using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudyTracker.API.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class UseStudySessionsAsDurationSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Never discard an unresolved historical total or guess its session dates.
            migrationBuilder.Sql("""
                LOCK TABLE "Studies" IN ACCESS EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Studies" WHERE "FocusedMinutes" <> 0) THEN
                        RAISE EXCEPTION 'Legacy Study.FocusedMinutes values require manual reconciliation into dated StudySessions before this migration. No data was removed.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropColumn(
                name: "FocusedMinutes",
                table: "Studies");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FocusedMinutes",
                table: "Studies",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }
    }
}
