using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantOrdering.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class EnsureSingleOpenSession : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_TableSessions_RestaurantTableId",
                table: "TableSessions",
                column: "RestaurantTableId",
                unique: true,
                filter: "\"IsOpen\" = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TableSessions_RestaurantTableId",
                table: "TableSessions");
        }
    }
}
