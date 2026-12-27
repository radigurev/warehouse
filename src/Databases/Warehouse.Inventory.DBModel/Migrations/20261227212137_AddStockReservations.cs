using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Warehouse.Inventory.DBModel.Migrations
{
    /// <inheritdoc />
    public partial class AddStockReservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StockReservations",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockLevelId = table.Column<int>(type: "int", nullable: false),
                    SalesOrderId = table.Column<int>(type: "int", nullable: false),
                    PickListLineId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ReleasedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockReservations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockReservations_StockLevels_StockLevelId",
                        column: x => x.StockLevelId,
                        principalSchema: "inventory",
                        principalTable: "StockLevels",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockReservations_PickListLineId_StockLevelId",
                schema: "inventory",
                table: "StockReservations",
                columns: new[] { "PickListLineId", "StockLevelId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockReservations_SalesOrderId",
                schema: "inventory",
                table: "StockReservations",
                column: "SalesOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_StockReservations_StockLevelId",
                schema: "inventory",
                table: "StockReservations",
                column: "StockLevelId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockReservations",
                schema: "inventory");
        }
    }
}
