using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudyTracker.API.Migrations.PostgreSql
{
    public partial class HashRefreshTokens : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(name: "Token", table: "RefreshTokens", newName: "TokenHash");
            migrationBuilder.RenameIndex(name: "IX_RefreshTokens_Token", table: "RefreshTokens",
                newName: "IX_RefreshTokens_TokenHash");
            // PostgreSQL's built-in SHA-256 needs no extension. Existing browser
            // cookies remain usable: only the server-side representation changes.
            migrationBuilder.Sql("""
                UPDATE "RefreshTokens"
                SET "TokenHash" = upper(encode(sha256(convert_to("TokenHash", 'UTF8')), 'hex'));
                """);
            migrationBuilder.AlterColumn<string>(name: "TokenHash", table: "RefreshTokens",
                type: "character varying(64)", maxLength: 64, nullable: false,
                oldClrType: typeof(string), oldType: "character varying(500)", oldMaxLength: 500);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Hashes cannot be reversed. A downgrade keeps the rows but ends all
            // existing sessions; users must sign in again with the older API.
            migrationBuilder.Sql("""
                UPDATE "RefreshTokens" SET "RevokedAt" = COALESCE("RevokedAt", CURRENT_TIMESTAMP);
                """);
            migrationBuilder.AlterColumn<string>(name: "TokenHash", table: "RefreshTokens",
                type: "character varying(500)", maxLength: 500, nullable: false,
                oldClrType: typeof(string), oldType: "character varying(64)", oldMaxLength: 64);
            migrationBuilder.RenameColumn(name: "TokenHash", table: "RefreshTokens", newName: "Token");
            migrationBuilder.RenameIndex(name: "IX_RefreshTokens_TokenHash", table: "RefreshTokens",
                newName: "IX_RefreshTokens_Token");
        }
    }
}
