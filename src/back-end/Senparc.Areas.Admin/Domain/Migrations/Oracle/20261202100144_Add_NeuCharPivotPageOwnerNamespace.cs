using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Senparc.Areas.Admin.Domain.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Add_NeuCharPivotPageOwnerNamespace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ADMIN_NeuCharPivotPage_PageKey_AdminUserId",
                table: "ADMIN_NeuCharPivotPage");

            migrationBuilder.AddColumn<int>(
                name: "OwnerId",
                table: "ADMIN_NeuCharPivotPageRevision",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OwnerType",
                table: "ADMIN_NeuCharPivotPageRevision",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "OwnerId",
                table: "ADMIN_NeuCharPivotPage",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OwnerType",
                table: "ADMIN_NeuCharPivotPage",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_NeuCharPivotPage_PageKey_OwnerType_OwnerId_AdminUserId",
                table: "ADMIN_NeuCharPivotPage",
                columns: new[] { "PageKey", "OwnerType", "OwnerId", "AdminUserId" },
                unique: true,
                filter: "\"OwnerId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ADMIN_NeuCharPivotPage_PageKey_OwnerType_OwnerId_AdminUserId",
                table: "ADMIN_NeuCharPivotPage");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "ADMIN_NeuCharPivotPageRevision");

            migrationBuilder.DropColumn(
                name: "OwnerType",
                table: "ADMIN_NeuCharPivotPageRevision");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "ADMIN_NeuCharPivotPage");

            migrationBuilder.DropColumn(
                name: "OwnerType",
                table: "ADMIN_NeuCharPivotPage");

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_NeuCharPivotPage_PageKey_AdminUserId",
                table: "ADMIN_NeuCharPivotPage",
                columns: new[] { "PageKey", "AdminUserId" },
                unique: true);
        }
    }
}
