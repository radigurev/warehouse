using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Warehouse.Inventory.DBModel.Migrations
{
    /// <inheritdoc />
    public partial class AddSourceEventIdToStockMovement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SourceEventId",
                schema: "inventory",
                table: "StockMovements",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockMovement_SourceEventId_Unique",
                schema: "inventory",
                table: "StockMovements",
                column: "SourceEventId",
                unique: true,
                filter: "[SourceEventId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockMovement_SourceEventId_Unique",
                schema: "inventory",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "SourceEventId",
                schema: "inventory",
                table: "StockMovements");
        }
    }
}
