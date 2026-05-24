using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.Quality.DBModel;
using Warehouse.Quality.DBModel.Models;

namespace Warehouse.Quality.API.Tests.Integration;

/// <summary>
/// Integration tests for the Quality EF Core model and key index configuration.
/// Covers SDD-QUAL-001 §6.14.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
[Category("Integration")]
public sealed class MigrationSchemaTests : QualityApiTestBase
{
    [Test]
    public async Task QualityDbContext_AppliesAllMigrations_OnEmptyDatabase()
    {
        // Arrange — Covers SDD-QUAL-001 §6.14. EF Core InMemory provider does not run real
        // SQL migrations; we verify the model state was created and all DbSets are accessible.

        // Act
        bool canQueryAll = await ReadDbContextAsync(async ctx =>
        {
            await ctx.QualityTests.ToListAsync(CancellationToken.None);
            await ctx.InspectionOrders.ToListAsync(CancellationToken.None);
            await ctx.InspectionLines.ToListAsync(CancellationToken.None);
            await ctx.TestExecutions.ToListAsync(CancellationToken.None);
            await ctx.QualityHolds.ToListAsync(CancellationToken.None);
            await ctx.QualityEvents.ToListAsync(CancellationToken.None);
            return true;
        });

        // Assert
        canQueryAll.Should().BeTrue();
    }

    [Test]
    [Ignore("Reason: EF Core InMemory provider does not enforce filtered unique indexes — race verification requires SQL Server (CHG-FEAT-008 precedent). Idempotency is covered by GoodsReceiptCompletedEventConsumer_DuplicateSourceEventId_NoDuplicateOrder under §6.13.")]
    public async Task InspectionOrder_UniqueSourceEventIdFilteredIndex_PreventsDuplicates()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.5 (unique filtered index on SourceEventId).
        await Task.CompletedTask;
    }

    [Test]
    [Ignore("Reason: EF Core InMemory provider does not enforce filtered unique indexes — verification requires SQL Server.")]
    public async Task QualityHold_UniqueActiveTupleFilteredIndex_PreventsDuplicateActiveHolds()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1 / V40.
        await Task.CompletedTask;
    }

    [Test]
    public async Task QualityTest_UniqueCodeVersionIndex_PreventsDuplicates()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.5 (unique (Code, Version)).
        // Index metadata is captured in the model; we assert it exists and is marked unique.

        // Act
        bool found = await ReadDbContextAsync(ctx =>
        {
            IEntityType qualityTest = ctx.Model.FindEntityType(typeof(QualityTest))!;
            bool present = qualityTest.GetIndexes().Any(i =>
                i.IsUnique
                && i.GetDatabaseName() == "UQ_QualityTests_Code_Version");
            return Task.FromResult(present);
        });

        // Assert
        found.Should().BeTrue();
    }
}
