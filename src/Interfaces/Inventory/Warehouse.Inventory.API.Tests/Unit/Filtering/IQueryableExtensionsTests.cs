using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.Enums;
using Warehouse.GenericFiltering;
using Warehouse.Inventory.API.Tests.Fixtures;
using Warehouse.Inventory.DBModel.Models;

namespace Warehouse.Inventory.API.Tests.Unit.Filtering;

/// <summary>
/// Unit tests for the column filters of the list endpoints, run on inventory entities.
/// <para>Links to specification SDD-INFRA-001 §2.18.</para>
/// </summary>
[TestFixture]
[Category("SDD-INFRA-001")]
public sealed class IQueryableExtensionsTests : InventoryTestBase
{
    [TestCase("(name,cn,'olt')", "BOLT-8", "BOLT-10")]
    [TestCase("(name,sw,'Bolt')", "BOLT-8", "BOLT-10")]
    [TestCase("(name,ew,'M8')", "BOLT-8", "NUT-8")]
    [TestCase("(name,eq,'Nut M8')", "NUT-8")]
    [TestCase("(name,nq,'Nut M8')", "BOLT-8", "BOLT-10")]
    [TestCase("(category.name,eq,'Bolts')", "BOLT-8", "BOLT-10")]
    [TestCase("(NAME,sw,'Nut')", "NUT-8")]
    [TestCase("(name,sw,'Bolt')and(name,ew,'M8')", "BOLT-8")]
    public async Task ApplyFilter_EachOperatorAndPath_ReturnsMatchingRows(string filter, params string[] expectedCodes)
    {
        // Arrange
        ProductCategory bolts = await SeedCategoryAsync("Bolts").ConfigureAwait(false);
        ProductCategory nuts = await SeedCategoryAsync("Nuts").ConfigureAwait(false);
        await SeedProductAsync("BOLT-8", "Bolt M8", bolts.Id).ConfigureAwait(false);
        await SeedProductAsync("BOLT-10", "Bolt M10", bolts.Id).ConfigureAwait(false);
        await SeedProductAsync("NUT-8", "Nut M8", nuts.Id).ConfigureAwait(false);

        // Act
        List<string> codes = await Context.Products.ApplyFilter(filter).Select(p => p.Code).ToListAsync().ConfigureAwait(false);

        // Assert
        codes.Should().BeEquivalentTo(expectedCodes);
    }

    [TestCase("O'Brien")]
    [TestCase("O'Brien (BG)")]
    [TestCase(@"C:\")]
    [TestCase("[abc]")]
    [TestCase("null")]
    [TestCase("\"")]
    [TestCase("\"abc\"")]
    [TestCase(" padded ")]
    [TestCase("a)b")]
    [TestCase("x')and(name,cn,'y")]
    [TestCase("x')and(name,cn,")]
    public async Task ApplyFilter_SpecialCharacters_FindsTheTextAsTyped(string name)
    {
        // Arrange
        await SeedProductAsync("MATCH", name).ConfigureAwait(false);
        await SeedProductAsync("OTHER", "Bolt M8").ConfigureAwait(false);
        string filter = $"(name,eq,'{name.Replace("'", @"\'")}')";

        // Act
        List<string> codes = await Context.Products.ApplyFilter(filter).Select(p => p.Code).ToListAsync().ConfigureAwait(false);

        // Assert
        codes.Should().Equal("MATCH");
    }

    [Test]
    public async Task ApplyFilter_SecondNavigationOfTheSameType_FiltersByThatNavigation()
    {
        // Arrange
        WarehouseEntity sofia = await SeedWarehouseAsync("SOF", "Sofia").ConfigureAwait(false);
        WarehouseEntity plovdiv = await SeedWarehouseAsync("PLD", "Plovdiv").ConfigureAwait(false);
        WarehouseTransfer toPlovdiv = await SeedTransferAsync(sofia.Id, plovdiv.Id).ConfigureAwait(false);
        await SeedTransferAsync(plovdiv.Id, sofia.Id).ConfigureAwait(false);

        // Act
        List<int> ids = await Context.WarehouseTransfers.ApplyFilter("(destinationWarehouse.name,cn,'Plov')")
            .Select(t => t.Id).ToListAsync().ConfigureAwait(false);

        // Assert
        ids.Should().Equal(toPlovdiv.Id);
    }

    [TestCase("(reasonCode,cn,'re')", StockMovementReason.Receipt, StockMovementReason.CustomerReturn)]
    [TestCase("(reasonCode,sw,'re')", StockMovementReason.Receipt)]
    [TestCase("(reasonCode,eq,'receipt')", StockMovementReason.Receipt)]
    [TestCase("(reasonCode,nq,'Receipt')", StockMovementReason.CustomerReturn, StockMovementReason.Shipment)]
    [TestCase("(reasonCode,cn,'xyz')")]
    public async Task ApplyFilter_ReasonCode_MatchesTheCodeName(string filter, params StockMovementReason[] expectedReasons)
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        foreach (StockMovementReason reason in new[] { StockMovementReason.Receipt, StockMovementReason.CustomerReturn, StockMovementReason.Shipment })
            Context.StockMovements.Add(new StockMovement { ProductId = product.Id, WarehouseId = warehouse.Id, Quantity = 1m, ReasonCode = reason });
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

        // Act
        List<StockMovementReason> reasons = await Context.StockMovements.ApplyFilter(filter)
            .Select(m => m.ReasonCode).ToListAsync().ConfigureAwait(false);

        // Assert
        reasons.Should().BeEquivalentTo(expectedReasons);
    }

    [Test]
    public async Task ApplyFilter_NotEqualsOnMissingLocation_KeepsRowsWithoutLocation()
    {
        // Arrange
        WarehouseEntity warehouse = await SeedWarehouseAsync().ConfigureAwait(false);
        Product product = await SeedProductAsync().ConfigureAwait(false);
        StorageLocation shelf = await SeedLocationAsync(warehouse.Id, name: "Shelf 1").ConfigureAwait(false);
        await SeedStockLevelAsync(product.Id, warehouse.Id, shelf.Id).ConfigureAwait(false);
        StockLevel withoutLocation = await SeedStockLevelAsync(product.Id, warehouse.Id).ConfigureAwait(false);

        // Act
        List<int> ids = await Context.StockLevels.ApplyFilter("(location.name,nq,'Shelf 1')")
            .Select(s => s.Id).ToListAsync().ConfigureAwait(false);

        // Assert
        ids.Should().Equal(withoutLocation.Id);
    }

    [TestCase("(colour,cn,'x')")]
    [TestCase("(name,xx,'x')")]
    [TestCase("name")]
    [TestCase("(name,eq,'a')or(name,eq,'b')")]
    [TestCase("(name,eq,'a'")]
    public void ApplyFilter_BrokenFilter_ThrowsFilterException(string filter)
    {
        // Act
        Action act = () => Context.Products.ApplyFilter(filter);

        // Assert
        act.Should().Throw<FilterException>();
    }
}
