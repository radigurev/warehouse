using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Warehouse.Mapping.Profiles.Production;
using Warehouse.Production.API.Constants;
using Warehouse.Production.DBModel;
using Warehouse.Production.DBModel.Models;

namespace Warehouse.Production.API.Tests.Fixtures;

/// <summary>
/// Base class for production domain unit tests. Provides a fresh InMemory database and a
/// real AutoMapper configured with the production mapping profile per test.
/// </summary>
public abstract class ProductionTestBase
{
    /// <summary>
    /// Gets the InMemory EF Core context for the current test.
    /// </summary>
    protected ProductionDbContext Context { get; private set; } = null!;

    /// <summary>
    /// Gets the pre-configured AutoMapper instance with the production mapping profile.
    /// </summary>
    protected IMapper Mapper { get; private set; } = null!;

    /// <summary>
    /// Initializes a fresh InMemory DbContext and AutoMapper instance per test.
    /// </summary>
    [SetUp]
    public virtual void SetUp()
    {
        DbContextOptions<ProductionDbContext> options = new DbContextOptionsBuilder<ProductionDbContext>()
            .UseInMemoryDatabase(databaseName: $"ProductionTest_{Guid.NewGuid()}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        Context = new ProductionDbContext(options);

        MapperConfiguration config = new(cfg =>
        {
            cfg.AddProfile<ProductionMappingProfile>();
        });

        Mapper = config.CreateMapper();
    }

    /// <summary>
    /// Disposes the DbContext after each test.
    /// </summary>
    [TearDown]
    public virtual void TearDown()
    {
        Context.Dispose();
    }

    /// <summary>
    /// Seeds a work center and returns the persisted entity.
    /// </summary>
    protected async Task<WorkCenter> SeedWorkCenterAsync(
        string code = "WC-001",
        string name = "Test Work Center",
        int warehouseId = 1,
        bool isActive = true)
    {
        WorkCenter workCenter = new()
        {
            Code = code,
            Name = name,
            WarehouseId = warehouseId,
            IsActive = isActive,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        };

        Context.WorkCenters.Add(workCenter);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return workCenter;
    }

    /// <summary>
    /// Seeds a production order in the specified status with one input line and one output line.
    /// </summary>
    protected async Task<ProductionOrder> SeedProductionOrderAsync(
        int workCenterId,
        string status = ProductionOrderStatus.Draft,
        int parentProductId = 100,
        int bomId = 200,
        int destinationWarehouseId = 1,
        decimal plannedOutputQuantity = 10m,
        int inputProductId = 101,
        decimal inputPlannedQuantity = 20m,
        bool includeInputLine = true,
        bool includeOutputLine = true)
    {
        ProductionOrder order = new()
        {
            MoNumber = $"MO-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString()[..4]}",
            Status = status,
            ParentProductId = parentProductId,
            BomId = bomId,
            PlannedOutputQuantity = plannedOutputQuantity,
            WorkCenterId = workCenterId,
            DestinationWarehouseId = destinationWarehouseId,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        };

        if (includeInputLine)
        {
            order.Lines.Add(new ProductionOrderLine
            {
                LineKind = ProductionOrderLineKind.Input,
                ProductId = inputProductId,
                PlannedQuantity = inputPlannedQuantity,
                ConsumedQuantity = 0m,
                ProducedQuantity = 0m
            });
        }

        if (includeOutputLine)
        {
            order.Lines.Add(new ProductionOrderLine
            {
                LineKind = ProductionOrderLineKind.Output,
                ProductId = parentProductId,
                PlannedQuantity = plannedOutputQuantity,
                ConsumedQuantity = 0m,
                ProducedQuantity = 0m
            });
        }

        Context.ProductionOrders.Add(order);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return order;
    }

    /// <summary>
    /// Seeds a material consumption row and returns the persisted entity.
    /// </summary>
    protected async Task<MaterialConsumption> SeedMaterialConsumptionAsync(
        int productionOrderId,
        int productionOrderLineId,
        int productId,
        decimal quantity = 5m,
        int warehouseId = 1,
        int? batchId = null)
    {
        MaterialConsumption consumption = new()
        {
            ProductionOrderId = productionOrderId,
            ProductionOrderLineId = productionOrderLineId,
            ProductId = productId,
            WarehouseId = warehouseId,
            Quantity = quantity,
            BatchId = batchId,
            ConsumedAtUtc = DateTime.UtcNow,
            ConsumedByUserId = 1
        };

        Context.MaterialConsumptions.Add(consumption);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return consumption;
    }

    /// <summary>
    /// Seeds a production output row and returns the persisted entity.
    /// </summary>
    protected async Task<ProductionOutput> SeedProductionOutputAsync(
        int productionOrderId,
        int productionOrderLineId,
        int productId,
        decimal quantity = 5m,
        int warehouseId = 1,
        int? batchId = null)
    {
        ProductionOutput output = new()
        {
            ProductionOrderId = productionOrderId,
            ProductionOrderLineId = productionOrderLineId,
            ProductId = productId,
            WarehouseId = warehouseId,
            Quantity = quantity,
            BatchId = batchId,
            ProducedAtUtc = DateTime.UtcNow,
            ProducedByUserId = 1
        };

        Context.ProductionOutputs.Add(output);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return output;
    }

    /// <summary>
    /// Seeds a production event row and returns the persisted entity.
    /// </summary>
    protected async Task<ProductionEvent> SeedProductionEventAsync(
        string eventType = "ProductionOrderCreated",
        string entityType = "ProductionOrder",
        int entityId = 1,
        int userId = 1,
        DateTime? occurredAtUtc = null,
        string? moNumber = null)
    {
        ProductionEvent productionEvent = new()
        {
            EventType = eventType,
            EntityType = entityType,
            EntityId = entityId,
            UserId = userId,
            OccurredAtUtc = occurredAtUtc ?? DateTime.UtcNow,
            MoNumber = moNumber
        };

        Context.ProductionEvents.Add(productionEvent);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return productionEvent;
    }
}
