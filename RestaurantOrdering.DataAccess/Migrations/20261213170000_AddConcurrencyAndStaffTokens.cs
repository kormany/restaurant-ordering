using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantOrdering.DataAccess.Migrations;

public partial class AddConcurrencyAndStaffTokens : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StaffTokens",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ExpiresAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_StaffTokens", row => row.Id));
        migrationBuilder.CreateIndex(name: "IX_StaffTokens_ExpiresAt", table: "StaffTokens", column: "ExpiresAt");
        migrationBuilder.AddColumn<int>(name: "Version", table: "MenuItems", type: "INTEGER", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<Guid>(name: "RequestId", table: "Orders", type: "TEXT", nullable: true);
        migrationBuilder.CreateIndex(name: "IX_Orders_TableSessionId_RequestId", table: "Orders",
            columns: new[] { "TableSessionId", "RequestId" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "StaffTokens");
        migrationBuilder.DropIndex(name: "IX_Orders_TableSessionId_RequestId", table: "Orders");
        migrationBuilder.DropColumn(name: "RequestId", table: "Orders");
        migrationBuilder.DropColumn(name: "Version", table: "MenuItems");
    }
}
