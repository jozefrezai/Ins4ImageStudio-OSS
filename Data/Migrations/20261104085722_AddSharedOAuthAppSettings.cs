using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ins4ImageStudio.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSharedOAuthAppSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BufferOAuthClientId",
                table: "RuntimeAiSettings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MetaOAuthAppId",
                table: "RuntimeAiSettings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProtectedBufferOAuthClientSecret",
                table: "RuntimeAiSettings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProtectedMetaOAuthAppSecret",
                table: "RuntimeAiSettings",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BufferOAuthClientId",
                table: "RuntimeAiSettings");

            migrationBuilder.DropColumn(
                name: "MetaOAuthAppId",
                table: "RuntimeAiSettings");

            migrationBuilder.DropColumn(
                name: "ProtectedBufferOAuthClientSecret",
                table: "RuntimeAiSettings");

            migrationBuilder.DropColumn(
                name: "ProtectedMetaOAuthAppSecret",
                table: "RuntimeAiSettings");
        }
    }
}
