using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Warehouse.Inventory.DBModel;
using Warehouse.Inventory.DBModel.Models;

namespace Warehouse.Inventory.API.Tests.Integration.Migrations;

/// <summary>
/// Verifies the EF Core model and migration metadata for the CHG-FEAT-008
/// SourceEventId addition on <see cref="StockMovement"/>.
/// <para>Links to specification CHG-FEAT-008 §2.5 B13 and §7.3.</para>
/// </summary>
[TestFixture]
[Category("CHG-FEAT-008")]
public sealed class StockMovementMigrationTests
{
    private InventoryDbContext _context = null!;

    [SetUp]
    public void SetUp()
    {
        DbContextOptions<InventoryDbContext> options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseInMemoryDatabase(databaseName: $"InventoryModel_{Guid.NewGuid()}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new InventoryDbContext(options);
    }

    [TearDown]
    public void TearDown()
    {
        _context.Dispose();
    }

    [Test]
    public void StockMovement_SourceEventId_Migration_AddsNullableColumnAndUniqueFilteredIndex()
    {
        // Arrange — Covers CHG-FEAT-008 §2.5 Rule B13 and §7.3 EF Core configuration.
        IEntityType? entityType = _context.Model.FindEntityType(typeof(StockMovement));

        // Act
        IProperty? property = entityType?.FindProperty(nameof(StockMovement.SourceEventId));
        IReadOnlyList<IIndex> indexes = entityType?.GetIndexes().ToList() ?? new List<IIndex>();
        IIndex? sourceEventIndex = indexes.FirstOrDefault(i =>
            (string?)i.FindAnnotation(RelationalAnnotationNames.Name)?.Value == "IX_StockMovement_SourceEventId_Unique");
        // The InMemory provider strips the relational column-type annotation at model build time,
        // but the value is still attached as an annotation we can read directly without going
        // through RelationalPropertyExtensions (which casts to RelationalTypeMapping).
        string? columnType = (string?)property?.FindAnnotation(RelationalAnnotationNames.ColumnType)?.Value;
        string? indexFilter = (string?)sourceEventIndex?.FindAnnotation(RelationalAnnotationNames.Filter)?.Value;

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            entityType.Should().NotBeNull();
            property.Should().NotBeNull();
            property!.IsNullable.Should().BeTrue();
            property.GetMaxLength().Should().Be(100);
            columnType.Should().Be("nvarchar(100)");

            sourceEventIndex.Should().NotBeNull();
            sourceEventIndex!.IsUnique.Should().BeTrue();
            indexFilter.Should().Be("[SourceEventId] IS NOT NULL");
            sourceEventIndex.Properties.Should().ContainSingle()
                .Which.Name.Should().Be(nameof(StockMovement.SourceEventId));
        }
    }
}
