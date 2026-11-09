using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudyTracker.API.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddNormalizedEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NormalizedEmail",
                table: "Users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");
                migrationBuilder.Sql("""
    DO $$
    BEGIN
        IF EXISTS (
            SELECT 1
            FROM public."Users"
            WHERE OCTET_LENGTH("Email") <> CHAR_LENGTH("Email")
        ) THEN
            RAISE EXCEPTION
                'Unicode e-posta bulundu; C# ile normalizasyon gereklidir.';
        END IF;
    END $$;

    UPDATE public."Users"
    SET "NormalizedEmail" = UPPER(
        BTRIM(
            "Email",
            ' ' || CHR(9) || CHR(10) || CHR(11) || CHR(12) || CHR(13)
        ) COLLATE "C"
    );
    """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NormalizedEmail",
                table: "Users");
        }
    }
}
