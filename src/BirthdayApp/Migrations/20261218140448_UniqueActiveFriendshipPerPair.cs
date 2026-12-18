using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BirthdayApp.Migrations
{
    /// <inheritdoc />
    public partial class UniqueActiveFriendshipPerPair : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UserHighId",
                table: "Friendships",
                type: "text",
                nullable: true,
                computedColumnSql: "GREATEST(\"RequesterId\", \"ReceiverId\")",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "UserLowId",
                table: "Friendships",
                type: "text",
                nullable: true,
                computedColumnSql: "LEAST(\"RequesterId\", \"ReceiverId\")",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_Friendships_UserLowId_UserHighId",
                table: "Friendships",
                columns: new[] { "UserLowId", "UserHighId" },
                unique: true,
                filter: "\"Status\" IN (0, 1, 3)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Friendships_UserLowId_UserHighId",
                table: "Friendships");

            migrationBuilder.DropColumn(
                name: "UserHighId",
                table: "Friendships");

            migrationBuilder.DropColumn(
                name: "UserLowId",
                table: "Friendships");
        }
    }
}
