using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Warehouse.EventLog.DBModel.Migrations
{
    /// <inheritdoc />
    public partial class AddQualityEventTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "eventlog");

            migrationBuilder.CreateTable(
                name: "OperationsEvents",
                schema: "eventlog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Domain = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    EntityId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    ReceivedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    Payload = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(36)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationsEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AuthEvents",
                schema: "eventlog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    Resource = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(45)", nullable: true),
                    Username = table.Column<string>(type: "nvarchar(50)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuthEvents_OperationsEvents_Id",
                        column: x => x.Id,
                        principalSchema: "eventlog",
                        principalTable: "OperationsEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CustomerEvents",
                schema: "eventlog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    CustomerName = table.Column<string>(type: "nvarchar(200)", nullable: true),
                    CustomerCode = table.Column<string>(type: "nvarchar(50)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerEvents_OperationsEvents_Id",
                        column: x => x.Id,
                        principalSchema: "eventlog",
                        principalTable: "OperationsEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FulfillmentEvents",
                schema: "eventlog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    CustomerName = table.Column<string>(type: "nvarchar(200)", nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(50)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FulfillmentEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FulfillmentEvents_OperationsEvents_Id",
                        column: x => x.Id,
                        principalSchema: "eventlog",
                        principalTable: "OperationsEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InventoryEvents",
                schema: "eventlog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    WarehouseName = table.Column<string>(type: "nvarchar(200)", nullable: true),
                    ProductInfo = table.Column<string>(type: "nvarchar(300)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InventoryEvents_OperationsEvents_Id",
                        column: x => x.Id,
                        principalSchema: "eventlog",
                        principalTable: "OperationsEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProductionEvents",
                schema: "eventlog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    MoNumber = table.Column<string>(type: "nvarchar(20)", nullable: true),
                    WorkCenterName = table.Column<string>(type: "nvarchar(200)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductionEvents_OperationsEvents_Id",
                        column: x => x.Id,
                        principalSchema: "eventlog",
                        principalTable: "OperationsEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseEvents",
                schema: "eventlog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    SupplierName = table.Column<string>(type: "nvarchar(200)", nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(50)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchaseEvents_OperationsEvents_Id",
                        column: x => x.Id,
                        principalSchema: "eventlog",
                        principalTable: "OperationsEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QualityEvents",
                schema: "eventlog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    InspectionOrderNumber = table.Column<string>(type: "nvarchar(30)", nullable: true),
                    QualityTestCode = table.Column<string>(type: "nvarchar(40)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QualityEvents_OperationsEvents_Id",
                        column: x => x.Id,
                        principalSchema: "eventlog",
                        principalTable: "OperationsEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OperationsEvents_CorrelationId",
                schema: "eventlog",
                table: "OperationsEvents",
                column: "CorrelationId",
                filter: "[CorrelationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OperationsEvents_Domain_OccurredAt",
                schema: "eventlog",
                table: "OperationsEvents",
                columns: new[] { "Domain", "OccurredAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_OperationsEvents_EntityType_EntityId",
                schema: "eventlog",
                table: "OperationsEvents",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationsEvents_EventType",
                schema: "eventlog",
                table: "OperationsEvents",
                column: "EventType");

            migrationBuilder.CreateIndex(
                name: "IX_OperationsEvents_OccurredAtUtc",
                schema: "eventlog",
                table: "OperationsEvents",
                column: "OccurredAtUtc",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_OperationsEvents_UserId",
                schema: "eventlog",
                table: "OperationsEvents",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UQ_OperationsEvents_Dedup",
                schema: "eventlog",
                table: "OperationsEvents",
                columns: new[] { "Domain", "EventType", "EntityType", "EntityId", "OccurredAtUtc" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuthEvents",
                schema: "eventlog");

            migrationBuilder.DropTable(
                name: "CustomerEvents",
                schema: "eventlog");

            migrationBuilder.DropTable(
                name: "FulfillmentEvents",
                schema: "eventlog");

            migrationBuilder.DropTable(
                name: "InventoryEvents",
                schema: "eventlog");

            migrationBuilder.DropTable(
                name: "ProductionEvents",
                schema: "eventlog");

            migrationBuilder.DropTable(
                name: "PurchaseEvents",
                schema: "eventlog");

            migrationBuilder.DropTable(
                name: "QualityEvents",
                schema: "eventlog");

            migrationBuilder.DropTable(
                name: "OperationsEvents",
                schema: "eventlog");
        }
    }
}
