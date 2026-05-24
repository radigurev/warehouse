using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Warehouse.Quality.DBModel.Migrations
{
    /// <inheritdoc />
    public partial class InitialQuality : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "quality");

            migrationBuilder.CreateTable(
                name: "InspectionOrders",
                schema: "quality",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InspectionOrderNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TriggerSource = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SourceReferenceType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    SourceReferenceId = table.Column<int>(type: "int", nullable: true),
                    SourceReferenceNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SourceEventId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    WarehouseId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    AggregateResult = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                    ModifiedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ModifiedByUserId = table.Column<int>(type: "int", nullable: true),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    StartedByUserId = table.Column<int>(type: "int", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CompletedByUserId = table.Column<int>(type: "int", nullable: true),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ClosedByUserId = table.Column<int>(type: "int", nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CancelledByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionOrders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QualityEvents",
                schema: "quality",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EventType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    InspectionOrderNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    QualityTestCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: true),
                    Payload = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QualityHolds",
                schema: "quality",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    BatchId = table.Column<int>(type: "int", nullable: false),
                    WarehouseId = table.Column<int>(type: "int", nullable: false),
                    LocationId = table.Column<int>(type: "int", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    InspectionOrderId = table.Column<int>(type: "int", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Active"),
                    PlacedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    PlacedByUserId = table.Column<int>(type: "int", nullable: false),
                    ReleasedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ReleasedByUserId = table.Column<int>(type: "int", nullable: true),
                    ReleaseReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityHolds", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QualityTests",
                schema: "quality",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    MeasurementKind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UnitOfMeasure = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    AcceptanceCriteriaJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                    ModifiedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ModifiedByUserId = table.Column<int>(type: "int", nullable: true),
                    ActivatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ActivatedByUserId = table.Column<int>(type: "int", nullable: true),
                    RetiredAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    RetiredByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityTests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InspectionLines",
                schema: "quality",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InspectionOrderId = table.Column<int>(type: "int", nullable: false),
                    QualityTestId = table.Column<int>(type: "int", nullable: false),
                    QualityTestCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    QualityTestVersion = table.Column<int>(type: "int", nullable: false),
                    MeasurementKind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    BatchId = table.Column<int>(type: "int", nullable: true),
                    LocationId = table.Column<int>(type: "int", nullable: true),
                    SampledQuantity = table.Column<decimal>(type: "decimal(18,4)", nullable: false, defaultValue: 0m),
                    ExecutionStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    LineResult = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Pending"),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                    ModifiedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ModifiedByUserId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InspectionLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InspectionLines_InspectionOrders_InspectionOrderId",
                        column: x => x.InspectionOrderId,
                        principalSchema: "quality",
                        principalTable: "InspectionOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TestExecutions",
                schema: "quality",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InspectionOrderId = table.Column<int>(type: "int", nullable: false),
                    InspectionLineId = table.Column<int>(type: "int", nullable: false),
                    QualityTestId = table.Column<int>(type: "int", nullable: false),
                    MeasurementKindSnapshot = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    NumericValue = table.Column<decimal>(type: "decimal(18,6)", nullable: true),
                    BooleanValue = table.Column<bool>(type: "bit", nullable: true),
                    VisualPassed = table.Column<bool>(type: "bit", nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ExecutedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ExecutedByUserId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestExecutions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TestExecutions_InspectionLines_InspectionLineId",
                        column: x => x.InspectionLineId,
                        principalSchema: "quality",
                        principalTable: "InspectionLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TestExecutions_InspectionOrders_InspectionOrderId",
                        column: x => x.InspectionOrderId,
                        principalSchema: "quality",
                        principalTable: "InspectionOrders",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionLines_InspectionOrderId",
                schema: "quality",
                table: "InspectionLines",
                column: "InspectionOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionLines_ProductId",
                schema: "quality",
                table: "InspectionLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "UQ_InspectionLines_Order_Test_Product_Batch",
                schema: "quality",
                table: "InspectionLines",
                columns: new[] { "InspectionOrderId", "QualityTestId", "ProductId", "BatchId" },
                unique: true,
                filter: "[BatchId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InspectionOrders_SourceReference",
                schema: "quality",
                table: "InspectionOrders",
                columns: new[] { "SourceReferenceType", "SourceReferenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionOrders_Status_CreatedAt",
                schema: "quality",
                table: "InspectionOrders",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_InspectionOrders_WarehouseId",
                schema: "quality",
                table: "InspectionOrders",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "UQ_InspectionOrders_InspectionOrderNumber",
                schema: "quality",
                table: "InspectionOrders",
                column: "InspectionOrderNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_InspectionOrders_SourceEventId_Filtered",
                schema: "quality",
                table: "InspectionOrders",
                column: "SourceEventId",
                unique: true,
                filter: "[SourceEventId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QualityEvents_CorrelationId",
                schema: "quality",
                table: "QualityEvents",
                column: "CorrelationId",
                filter: "[CorrelationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QualityEvents_EntityType_EntityId",
                schema: "quality",
                table: "QualityEvents",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityEvents_EventType",
                schema: "quality",
                table: "QualityEvents",
                column: "EventType");

            migrationBuilder.CreateIndex(
                name: "IX_QualityEvents_InspectionOrderNumber",
                schema: "quality",
                table: "QualityEvents",
                column: "InspectionOrderNumber");

            migrationBuilder.CreateIndex(
                name: "IX_QualityEvents_OccurredAt",
                schema: "quality",
                table: "QualityEvents",
                column: "OccurredAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_QualityHolds_InspectionOrderId",
                schema: "quality",
                table: "QualityHolds",
                column: "InspectionOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_QualityHolds_ProductId",
                schema: "quality",
                table: "QualityHolds",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_QualityHolds_Status_PlacedAt",
                schema: "quality",
                table: "QualityHolds",
                columns: new[] { "Status", "PlacedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UQ_QualityHolds_ActiveTuple",
                schema: "quality",
                table: "QualityHolds",
                columns: new[] { "ProductId", "BatchId", "WarehouseId", "LocationId" },
                unique: true,
                filter: "[Status] = 'Active'");

            migrationBuilder.CreateIndex(
                name: "IX_QualityTests_MeasurementKind",
                schema: "quality",
                table: "QualityTests",
                column: "MeasurementKind");

            migrationBuilder.CreateIndex(
                name: "IX_QualityTests_Status",
                schema: "quality",
                table: "QualityTests",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "UQ_QualityTests_Code_Version",
                schema: "quality",
                table: "QualityTests",
                columns: new[] { "Code", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TestExecutions_InspectionOrderId",
                schema: "quality",
                table: "TestExecutions",
                column: "InspectionOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_TestExecutions_LineId_ExecutedAt",
                schema: "quality",
                table: "TestExecutions",
                columns: new[] { "InspectionLineId", "ExecutedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QualityEvents",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityHolds",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "QualityTests",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "TestExecutions",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "InspectionLines",
                schema: "quality");

            migrationBuilder.DropTable(
                name: "InspectionOrders",
                schema: "quality");
        }
    }
}
