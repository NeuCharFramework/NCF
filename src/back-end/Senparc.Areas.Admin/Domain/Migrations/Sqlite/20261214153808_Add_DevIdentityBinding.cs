using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Senparc.Areas.Admin.Domain.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class Add_DevIdentityBinding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ADMIN_DevIdentityBindings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Issuer = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    Subject = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    TenantKey = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    AdminUserId = table.Column<int>(type: "INTEGER", nullable: false),
                    BoundAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Flag = table.Column<bool>(type: "INTEGER", nullable: false),
                    AddTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastUpdateTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                    TenantId = table.Column<int>(type: "INTEGER", nullable: false),
                    AdminRemark = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    Remark = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ADMIN_DevIdentityBindings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_DevIdentityBindings_AdminUserId_Issuer_TenantKey",
                table: "ADMIN_DevIdentityBindings",
                columns: new[] { "AdminUserId", "Issuer", "TenantKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMIN_DevIdentityBindings_Issuer_Subject_TenantKey",
                table: "ADMIN_DevIdentityBindings",
                columns: new[] { "Issuer", "Subject", "TenantKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ADMIN_DevIdentityBindings");
        }
    }
}
