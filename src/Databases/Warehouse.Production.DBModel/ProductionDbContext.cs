using Microsoft.EntityFrameworkCore;
using Warehouse.Production.DBModel.Models;

namespace Warehouse.Production.DBModel;

/// <summary>
/// EF Core database context for the production domain.
/// </summary>
public sealed class ProductionDbContext : DbContext
{
    /// <summary>
    /// Initializes a new instance using the specified options.
    /// </summary>
    public ProductionDbContext(DbContextOptions<ProductionDbContext> options) : base(options)
    {
    }

    /// <summary>
    /// Gets or sets the WorkCenters DbSet.
    /// </summary>
    public DbSet<WorkCenter> WorkCenters { get; set; } = null!;

    /// <summary>
    /// Gets or sets the ProductionOrders DbSet.
    /// </summary>
    public DbSet<ProductionOrder> ProductionOrders { get; set; } = null!;

    /// <summary>
    /// Gets or sets the ProductionOrderLines DbSet.
    /// </summary>
    public DbSet<ProductionOrderLine> ProductionOrderLines { get; set; } = null!;

    /// <summary>
    /// Gets or sets the MaterialConsumptions DbSet.
    /// </summary>
    public DbSet<MaterialConsumption> MaterialConsumptions { get; set; } = null!;

    /// <summary>
    /// Gets or sets the ProductionOutputs DbSet.
    /// </summary>
    public DbSet<ProductionOutput> ProductionOutputs { get; set; } = null!;

    /// <summary>
    /// Gets or sets the ProductionEvents DbSet.
    /// </summary>
    public DbSet<ProductionEvent> ProductionEvents { get; set; } = null!;

    /// <summary>
    /// Configures entity defaults, indexes, and relationships via Fluent API.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureWorkCenter(modelBuilder);
        ConfigureProductionOrder(modelBuilder);
        ConfigureProductionOrderLine(modelBuilder);
        ConfigureMaterialConsumption(modelBuilder);
        ConfigureProductionOutput(modelBuilder);
        ConfigureProductionEvent(modelBuilder);
    }

    /// <summary>
    /// Configures the WorkCenter entity mapping, constraints, and indexes.
    /// </summary>
    private static void ConfigureWorkCenter(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WorkCenter>(e =>
        {
            e.ToTable("WorkCenters", "production");
            e.HasKey(p => p.Id).HasName("PK_WorkCenters");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.Code).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            e.Property(p => p.Name).IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            e.Property(p => p.WarehouseId).IsRequired();
            e.Property(p => p.Description).HasMaxLength(1000).HasColumnType("nvarchar(1000)");
            e.Property(p => p.CapacityPerHour).HasColumnType("decimal(18,4)");
            e.Property(p => p.Notes).HasMaxLength(2000).HasColumnType("nvarchar(2000)");
            e.Property(p => p.IsActive).IsRequired().HasDefaultValue(true);
            e.Property(p => p.CreatedAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.CreatedByUserId).IsRequired();
            e.Property(p => p.ModifiedAtUtc).HasColumnType("datetime2(7)");

            e.HasIndex(p => p.Code).IsUnique().HasDatabaseName("IX_WorkCenters_Code");
            e.HasIndex(p => p.WarehouseId).HasDatabaseName("IX_WorkCenters_WarehouseId");
            e.HasIndex(p => p.Name).HasDatabaseName("IX_WorkCenters_Name");
        });
    }

    /// <summary>
    /// Configures the ProductionOrder entity mapping, constraints, indexes, and relationships.
    /// </summary>
    private static void ConfigureProductionOrder(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductionOrder>(e =>
        {
            e.ToTable("ProductionOrders", "production");
            e.HasKey(p => p.Id).HasName("PK_ProductionOrders");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.MoNumber).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            e.Property(p => p.Status).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)").HasDefaultValue("Draft");
            e.Property(p => p.ParentProductId).IsRequired();
            e.Property(p => p.BomId).IsRequired();
            e.Property(p => p.PlannedOutputQuantity).IsRequired().HasColumnType("decimal(18,4)");
            e.Property(p => p.WorkCenterId).IsRequired();
            e.Property(p => p.DestinationWarehouseId).IsRequired();
            e.Property(p => p.PlannedStartDate).HasColumnType("date");
            e.Property(p => p.PlannedEndDate).HasColumnType("date");
            e.Property(p => p.Notes).HasMaxLength(2000).HasColumnType("nvarchar(2000)");
            e.Property(p => p.CreatedAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.CreatedByUserId).IsRequired();
            e.Property(p => p.ModifiedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.ReleasedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.StartedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.CompletedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.ClosedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.CancelledAtUtc).HasColumnType("datetime2(7)");

            e.HasIndex(p => p.MoNumber).IsUnique().HasDatabaseName("IX_ProductionOrders_MoNumber");
            e.HasIndex(p => p.Status).HasDatabaseName("IX_ProductionOrders_Status");
            e.HasIndex(p => p.ParentProductId).HasDatabaseName("IX_ProductionOrders_ParentProductId");
            e.HasIndex(p => p.WorkCenterId).HasDatabaseName("IX_ProductionOrders_WorkCenterId");
            e.HasIndex(p => p.DestinationWarehouseId).HasDatabaseName("IX_ProductionOrders_DestinationWarehouseId");
            e.HasIndex(p => p.CreatedAtUtc).HasDatabaseName("IX_ProductionOrders_CreatedAtUtc");

            e.HasOne(mo => mo.WorkCenter)
                .WithMany(wc => wc.ProductionOrders)
                .HasForeignKey(mo => mo.WorkCenterId)
                .OnDelete(DeleteBehavior.NoAction);
        });
    }

    /// <summary>
    /// Configures the ProductionOrderLine entity mapping, constraints, indexes, and relationships.
    /// </summary>
    private static void ConfigureProductionOrderLine(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductionOrderLine>(e =>
        {
            e.ToTable("ProductionOrderLines", "production");
            e.HasKey(p => p.Id).HasName("PK_ProductionOrderLines");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.ProductionOrderId).IsRequired();
            e.Property(p => p.LineKind).IsRequired().HasMaxLength(10).HasColumnType("nvarchar(10)");
            e.Property(p => p.ProductId).IsRequired();
            e.Property(p => p.PlannedQuantity).IsRequired().HasColumnType("decimal(18,4)");
            e.Property(p => p.ConsumedQuantity).IsRequired().HasColumnType("decimal(18,4)").HasDefaultValue(0m);
            e.Property(p => p.ProducedQuantity).IsRequired().HasColumnType("decimal(18,4)").HasDefaultValue(0m);
            e.Property(p => p.Notes).HasMaxLength(500).HasColumnType("nvarchar(500)");

            e.HasIndex(p => p.ProductionOrderId).HasDatabaseName("IX_ProductionOrderLines_ProductionOrderId");
            e.HasIndex(p => new { p.ProductionOrderId, p.LineKind, p.ProductId })
                .IsUnique()
                .HasDatabaseName("IX_ProductionOrderLines_MoId_Kind_ProductId");

            e.HasOne(l => l.ProductionOrder)
                .WithMany(mo => mo.Lines)
                .HasForeignKey(l => l.ProductionOrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>
    /// Configures the MaterialConsumption entity mapping, constraints, indexes, and relationships.
    /// </summary>
    private static void ConfigureMaterialConsumption(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MaterialConsumption>(e =>
        {
            e.ToTable("MaterialConsumptions", "production");
            e.HasKey(p => p.Id).HasName("PK_MaterialConsumptions");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.ProductionOrderId).IsRequired();
            e.Property(p => p.ProductionOrderLineId).IsRequired();
            e.Property(p => p.ProductId).IsRequired();
            e.Property(p => p.WarehouseId).IsRequired();
            e.Property(p => p.LocationId);
            e.Property(p => p.BatchId);
            e.Property(p => p.Quantity).IsRequired().HasColumnType("decimal(18,4)");
            e.Property(p => p.Notes).HasMaxLength(500).HasColumnType("nvarchar(500)");
            e.Property(p => p.ConsumedAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.ConsumedByUserId).IsRequired();

            e.HasIndex(p => p.ProductionOrderId).HasDatabaseName("IX_MaterialConsumptions_ProductionOrderId");
            e.HasIndex(p => p.ProductId).HasDatabaseName("IX_MaterialConsumptions_ProductId");
            e.HasIndex(p => p.ConsumedAtUtc).HasDatabaseName("IX_MaterialConsumptions_ConsumedAtUtc");

            e.HasOne(c => c.ProductionOrder)
                .WithMany(mo => mo.MaterialConsumptions)
                .HasForeignKey(c => c.ProductionOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(c => c.ProductionOrderLine)
                .WithMany()
                .HasForeignKey(c => c.ProductionOrderLineId)
                .OnDelete(DeleteBehavior.NoAction);
        });
    }

    /// <summary>
    /// Configures the ProductionOutput entity mapping, constraints, indexes, and relationships.
    /// </summary>
    private static void ConfigureProductionOutput(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductionOutput>(e =>
        {
            e.ToTable("ProductionOutputs", "production");
            e.HasKey(p => p.Id).HasName("PK_ProductionOutputs");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.ProductionOrderId).IsRequired();
            e.Property(p => p.ProductionOrderLineId).IsRequired();
            e.Property(p => p.ProductId).IsRequired();
            e.Property(p => p.WarehouseId).IsRequired();
            e.Property(p => p.LocationId);
            e.Property(p => p.BatchId);
            e.Property(p => p.Quantity).IsRequired().HasColumnType("decimal(18,4)");
            e.Property(p => p.Notes).HasMaxLength(500).HasColumnType("nvarchar(500)");
            e.Property(p => p.ProducedAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.ProducedByUserId).IsRequired();

            e.HasIndex(p => p.ProductionOrderId).HasDatabaseName("IX_ProductionOutputs_ProductionOrderId");
            e.HasIndex(p => p.ProductId).HasDatabaseName("IX_ProductionOutputs_ProductId");
            e.HasIndex(p => p.ProducedAtUtc).HasDatabaseName("IX_ProductionOutputs_ProducedAtUtc");

            e.HasOne(o => o.ProductionOrder)
                .WithMany(mo => mo.ProductionOutputs)
                .HasForeignKey(o => o.ProductionOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(o => o.ProductionOrderLine)
                .WithMany()
                .HasForeignKey(o => o.ProductionOrderLineId)
                .OnDelete(DeleteBehavior.NoAction);
        });
    }

    /// <summary>
    /// Configures the ProductionEvent entity mapping, constraints, and indexes.
    /// </summary>
    private static void ConfigureProductionEvent(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductionEvent>(e =>
        {
            e.ToTable("ProductionEvents", "production");
            e.HasKey(p => p.Id).HasName("PK_ProductionEvents");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.EventType).IsRequired().HasMaxLength(50).HasColumnType("nvarchar(50)");
            e.Property(p => p.EntityType).IsRequired().HasMaxLength(50).HasColumnType("nvarchar(50)");
            e.Property(p => p.EntityId).IsRequired();
            e.Property(p => p.UserId).IsRequired();
            e.Property(p => p.OccurredAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.MoNumber).HasMaxLength(20).HasColumnType("nvarchar(20)");
            e.Property(p => p.WorkCenterName).HasMaxLength(200).HasColumnType("nvarchar(200)");
            e.Property(p => p.CorrelationId).HasMaxLength(36).HasColumnType("nvarchar(36)");
            e.Property(p => p.Payload).HasColumnType("nvarchar(max)");

            e.HasIndex(p => p.EventType).HasDatabaseName("IX_ProductionEvents_EventType");
            e.HasIndex(p => new { p.EntityType, p.EntityId }).HasDatabaseName("IX_ProductionEvents_EntityType_EntityId");
            e.HasIndex(p => p.OccurredAtUtc).HasDatabaseName("IX_ProductionEvents_OccurredAtUtc");
            e.HasIndex(p => p.CorrelationId)
                .HasDatabaseName("IX_ProductionEvents_CorrelationId")
                .HasFilter("[CorrelationId] IS NOT NULL");
        });
    }
}
