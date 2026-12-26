using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PCBetaMAUI.Migrations;

[Migration("202610120001_AddUserViewHistory")]
public partial class AddUserViewHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE IF NOT EXISTS UserViewHistories (
                Id INTEGER NOT NULL CONSTRAINT PK_UserViewHistories PRIMARY KEY AUTOINCREMENT,
                UserId TEXT NOT NULL,
                UserName TEXT NOT NULL,
                ThreadTitle TEXT NOT NULL,
                ThreadOwnerName TEXT NOT NULL,
                ThreadOwnerUserID TEXT NOT NULL,
                ThreadUri TEXT NOT NULL,
                ThreadID TEXT NOT NULL,
                ThreadCategory TEXT NOT NULL,
                ThreadPostTime TEXT NOT NULL,
                CreateAt TEXT NOT NULL
            );
            """);

        migrationBuilder.Sql("""
            CREATE UNIQUE INDEX IF NOT EXISTS IX_UserViewHistories_UserId_ThreadID
            ON UserViewHistories (UserId, ThreadID);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "UserViewHistories");
    }
}
