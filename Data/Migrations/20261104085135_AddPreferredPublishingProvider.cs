using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ins4ImageStudio.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPreferredPublishingProvider : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LeaseExpiresAtUtc",
                table: "UserUsageReservations",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "PreferredPublishingProvider",
                table: "AspNetUsers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Buffer");

            migrationBuilder.CreateTable(
                name: "OAuthFlowStates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StateHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ProtectedCodeVerifier = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OAuthFlowStates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OAuthFlowStates_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OAuthFlowStates_StateHash",
                table: "OAuthFlowStates",
                column: "StateHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OAuthFlowStates_UserId_Provider_ExpiresAtUtc",
                table: "OAuthFlowStates",
                columns: new[] { "UserId", "Provider", "ExpiresAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OAuthFlowStates");

            migrationBuilder.DropColumn(
                name: "LeaseExpiresAtUtc",
                table: "UserUsageReservations");

            migrationBuilder.DropColumn(
                name: "PreferredPublishingProvider",
                table: "AspNetUsers");
        }
    }
}
