using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Warehouse.Quality.DBModel.Migrations
{
    /// <inheritdoc />
    public partial class AddProductQualityTestRequirements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProductQualityTestRequirements",
                schema: "quality",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    QualityTestId = table.Column<int>(type: "int", nullable: false),
                    RequiredOn = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                    DeactivatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    DeactivatedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductQualityTestRequirements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductQualityTestRequirements_QualityTests_QualityTestId",
                        column: x => x.QualityTestId,
                        principalSchema: "quality",
                        principalTable: "QualityTests",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductQualityTestRequirements_ProductId",
                schema: "quality",
                table: "ProductQualityTestRequirements",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductQualityTestRequirements_QualityTestId",
                schema: "quality",
                table: "ProductQualityTestRequirements",
                column: "QualityTestId");

            migrationBuilder.CreateIndex(
                name: "UQ_ProductQualityTestRequirements_Product_Test_Active",
                schema: "quality",
                table: "ProductQualityTestRequirements",
                columns: new[] { "ProductId", "QualityTestId" },
                unique: true,
                filter: "[IsActive] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductQualityTestRequirements",
                schema: "quality");
        }
    }
}
