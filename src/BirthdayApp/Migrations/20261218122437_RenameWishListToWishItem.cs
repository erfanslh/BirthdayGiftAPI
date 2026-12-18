using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BirthdayApp.Migrations
{
    /// <summary>
    /// Scaffolded with `dotnet ef migrations add`, then corrected: EF generated DropTable + CreateTable,
    /// which would delete every wish. This version renames the table and its keys instead, so existing
    /// data is kept (verified by MigrationTests).
    /// </summary>
    public partial class RenameWishListToWishItem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Wishlists_AspNetUsers_OwnerId",
                table: "Wishlists");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Wishlists",
                table: "Wishlists");

            migrationBuilder.RenameTable(
                name: "Wishlists",
                newName: "WishItems");

            migrationBuilder.RenameIndex(
                name: "IX_Wishlists_OwnerId",
                table: "WishItems",
                newName: "IX_WishItems_OwnerId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WishItems",
                table: "WishItems",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_WishItems_AspNetUsers_OwnerId",
                table: "WishItems",
                column: "OwnerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WishItems_AspNetUsers_OwnerId",
                table: "WishItems");

            migrationBuilder.DropPrimaryKey(
                name: "PK_WishItems",
                table: "WishItems");

            migrationBuilder.RenameTable(
                name: "WishItems",
                newName: "Wishlists");

            migrationBuilder.RenameIndex(
                name: "IX_WishItems_OwnerId",
                table: "Wishlists",
                newName: "IX_Wishlists_OwnerId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Wishlists",
                table: "Wishlists",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Wishlists_AspNetUsers_OwnerId",
                table: "Wishlists",
                column: "OwnerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
