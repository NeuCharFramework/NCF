using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Senparc.Areas.Admin.Domain.Migrations.Dm
{
    /// <inheritdoc />
    public partial class Add_NeuCharPivotPage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<byte[]>(
                name: "Payload",
                table: "ADMIN_AdminChatMemoryState",
                type: "VARBINARY(32767)",
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "BLOB");

            migrationBuilder.CreateTable(
                name: "ADMIN_NeuCharPivotPage",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INT", nullable: false)
                        .Annotation("Dm:Identity", "1, 1"),
                    PageKey = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "NVARCHAR2(32767)", nullable: true),
                    AdminUserId = table.Column<int>(type: "INT", nullable: false),
                    CurrentRevision = table.Column<int>(type: "INT", nullable: false),
                    PublishedRevisionId = table.Column<int>(type: "INT", nullable: true),
                    IsEnabled = table.Column<bool>(type: "BIT", nullable: false),
                    Flag = table.Column<bool>(type: "BIT", nullable: false),
                    AddTime = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LastUpdateTime = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TenantId = table.Column<int>(type: "INT", nullable: false),
                    AdminRemark = table.Column<string>(type: "NVARCHAR2(300)", maxLength: 300, nullable: true),
                    Remark = table.Column<string>(type: "NVARCHAR2(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ADMIN_NeuCharPivotPage", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ADMIN_NeuCharPivotPageRevision",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INT", nullable: false)
                        .Annotation("Dm:Identity", "1, 1"),
                    PageId = table.Column<int>(type: "INT", nullable: false),
                    Revision = table.Column<int>(type: "INT", nullable: false),
                    SchemaVersion = table.Column<int>(type: "INT", nullable: false),
                    DefinitionJson = table.Column<string>(type: "NVARCHAR2(32767)", nullable: false),
                    Status = table.Column<int>(type: "INT", nullable: false),
                    AdminUserId = table.Column<int>(type: "INT", nullable: false),
                    ChangeSetId = table.Column<Guid>(type: "CHAR(36)", nullable: true),
                    Flag = table.Column<bool>(type: "BIT", nullable: false),
                    AddTime = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    LastUpdateTime = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TenantId = table.Column<int>(type: "INT", nullable: false),
                    AdminRemark = table.Column<string>(type: "NVARCHAR2(300)", maxLength: 300, nullable: true),
                    Remark = table.Column<string>(type: "NVARCHAR2(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ADMIN_NeuCharPivotPageRevision", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_NeuCharPivotPage_PageKey_AdminUserId",
                table: "ADMIN_NeuCharPivotPage",
                columns: new[] { "PageKey", "AdminUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_NeuCharPivotPageRevision_PageId_Revision",
                table: "ADMIN_NeuCharPivotPageRevision",
                columns: new[] { "PageId", "Revision" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ADMIN_NeuCharPivotPage");

            migrationBuilder.DropTable(
                name: "ADMIN_NeuCharPivotPageRevision");

            migrationBuilder.AlterColumn<byte[]>(
                name: "Payload",
                table: "ADMIN_AdminChatMemoryState",
                type: "BLOB",
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "VARBINARY(32767)");
        }
    }
}
