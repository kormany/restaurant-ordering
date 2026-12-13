using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantOrdering.DataAccess.Migrations;

public partial class AddWaiterCallsAndMenuMetadata : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "Allergens", table: "MenuItems", type: "INTEGER", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<int>(name: "Tags", table: "MenuItems", type: "INTEGER", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<Guid>(name: "WaiterCallId", table: "TableSessions", type: "TEXT", nullable: true);
        migrationBuilder.AddColumn<string>(name: "WaiterCallReason", table: "TableSessions", type: "TEXT", maxLength: 200, nullable: true);
        migrationBuilder.AddColumn<DateTime>(name: "WaiterCalledAt", table: "TableSessions", type: "TEXT", nullable: true);
        migrationBuilder.AddColumn<DateTime>(name: "WaiterAcknowledgedAt", table: "TableSessions", type: "TEXT", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Allergens", table: "MenuItems");
        migrationBuilder.DropColumn(name: "Tags", table: "MenuItems");
        migrationBuilder.DropColumn(name: "WaiterCallId", table: "TableSessions");
        migrationBuilder.DropColumn(name: "WaiterCallReason", table: "TableSessions");
        migrationBuilder.DropColumn(name: "WaiterCalledAt", table: "TableSessions");
        migrationBuilder.DropColumn(name: "WaiterAcknowledgedAt", table: "TableSessions");
    }
}
