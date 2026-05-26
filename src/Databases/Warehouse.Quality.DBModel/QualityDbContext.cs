using Microsoft.EntityFrameworkCore;
using Warehouse.Quality.DBModel.Models;

namespace Warehouse.Quality.DBModel;

/// <summary>
/// EF Core database context for the quality domain (SDD-QUAL-001).
/// </summary>
public sealed class QualityDbContext : DbContext
{
    /// <summary>
    /// Initializes a new instance using the specified options.
    /// </summary>
    public QualityDbContext(DbContextOptions<QualityDbContext> options) : base(options)
    {
    }

    /// <summary>Gets or sets the QualityTests DbSet.</summary>
    public DbSet<QualityTest> QualityTests { get; set; } = null!;

    /// <summary>Gets or sets the InspectionOrders DbSet.</summary>
    public DbSet<InspectionOrder> InspectionOrders { get; set; } = null!;

    /// <summary>Gets or sets the InspectionLines DbSet.</summary>
    public DbSet<InspectionLine> InspectionLines { get; set; } = null!;

    /// <summary>Gets or sets the TestExecutions DbSet.</summary>
    public DbSet<TestExecution> TestExecutions { get; set; } = null!;

    /// <summary>Gets or sets the QualityHolds DbSet.</summary>
    public DbSet<QualityHold> QualityHolds { get; set; } = null!;

    /// <summary>Gets or sets the QualityEvents DbSet.</summary>
    public DbSet<QualityEvent> QualityEvents { get; set; } = null!;

    /// <summary>Gets or sets the ProductQualityTestRequirements DbSet (CHG-FEAT-010).</summary>
    public DbSet<ProductQualityTestRequirement> ProductQualityTestRequirements { get; set; } = null!;

    /// <summary>
    /// Configures entity defaults, indexes, and relationships via Fluent API.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureQualityTest(modelBuilder);
        ConfigureInspectionOrder(modelBuilder);
        ConfigureInspectionLine(modelBuilder);
        ConfigureTestExecution(modelBuilder);
        ConfigureQualityHold(modelBuilder);
        ConfigureQualityEvent(modelBuilder);
        ConfigureProductQualityTestRequirement(modelBuilder);
    }

    /// <summary>
    /// Configures the QualityTest entity mapping, constraints, and indexes.
    /// </summary>
    private static void ConfigureQualityTest(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QualityTest>(e =>
        {
            e.ToTable("QualityTests", "quality");
            e.HasKey(p => p.Id).HasName("PK_QualityTests");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.Code).IsRequired().HasMaxLength(40).HasColumnType("nvarchar(40)");
            e.Property(p => p.Version).IsRequired();
            e.Property(p => p.Name).IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            e.Property(p => p.Description).HasMaxLength(2000).HasColumnType("nvarchar(2000)");
            e.Property(p => p.MeasurementKind).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            e.Property(p => p.UnitOfMeasure).HasMaxLength(20).HasColumnType("nvarchar(20)");
            e.Property(p => p.AcceptanceCriteriaJson).IsRequired().HasColumnType("nvarchar(max)");
            e.Property(p => p.Status).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)").HasDefaultValue("Draft");
            e.Property(p => p.CreatedAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.CreatedByUserId).IsRequired();
            e.Property(p => p.ModifiedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.ActivatedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.RetiredAtUtc).HasColumnType("datetime2(7)");

            e.HasIndex(p => new { p.Code, p.Version })
                .IsUnique()
                .HasDatabaseName("UQ_QualityTests_Code_Version");
            e.HasIndex(p => p.Status).HasDatabaseName("IX_QualityTests_Status");
            e.HasIndex(p => p.MeasurementKind).HasDatabaseName("IX_QualityTests_MeasurementKind");
        });
    }

    /// <summary>
    /// Configures the InspectionOrder entity mapping, constraints, indexes, and relationships.
    /// </summary>
    private static void ConfigureInspectionOrder(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InspectionOrder>(e =>
        {
            e.ToTable("InspectionOrders", "quality");
            e.HasKey(p => p.Id).HasName("PK_InspectionOrders");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.InspectionOrderNumber).IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            e.Property(p => p.TriggerSource).IsRequired().HasMaxLength(30).HasColumnType("nvarchar(30)");
            e.Property(p => p.SourceReferenceType).HasMaxLength(30).HasColumnType("nvarchar(30)");
            e.Property(p => p.SourceReferenceNumber).HasMaxLength(50).HasColumnType("nvarchar(50)");
            e.Property(p => p.SourceEventId).HasMaxLength(100).HasColumnType("nvarchar(100)");
            e.Property(p => p.WarehouseId).IsRequired();
            e.Property(p => p.Status).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)").HasDefaultValue("Draft");
            e.Property(p => p.AggregateResult).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)").HasDefaultValue("Pending");
            e.Property(p => p.Notes).HasMaxLength(2000).HasColumnType("nvarchar(2000)");
            e.Property(p => p.CreatedAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.CreatedByUserId).IsRequired();
            e.Property(p => p.ModifiedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.StartedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.CompletedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.ClosedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.CancelledAtUtc).HasColumnType("datetime2(7)");

            e.HasIndex(p => p.InspectionOrderNumber)
                .IsUnique()
                .HasDatabaseName("UQ_InspectionOrders_InspectionOrderNumber");
            e.HasIndex(p => p.SourceEventId)
                .IsUnique()
                .HasDatabaseName("UQ_InspectionOrders_SourceEventId_Filtered")
                .HasFilter("[SourceEventId] IS NOT NULL");
            e.HasIndex(p => new { p.Status, p.CreatedAtUtc })
                .HasDatabaseName("IX_InspectionOrders_Status_CreatedAt");
            e.HasIndex(p => p.WarehouseId).HasDatabaseName("IX_InspectionOrders_WarehouseId");
            e.HasIndex(p => new { p.SourceReferenceType, p.SourceReferenceId })
                .HasDatabaseName("IX_InspectionOrders_SourceReference");
        });
    }

    /// <summary>
    /// Configures the InspectionLine entity mapping, constraints, indexes, and relationships.
    /// </summary>
    private static void ConfigureInspectionLine(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InspectionLine>(e =>
        {
            e.ToTable("InspectionLines", "quality");
            e.HasKey(p => p.Id).HasName("PK_InspectionLines");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.InspectionOrderId).IsRequired();
            e.Property(p => p.QualityTestId).IsRequired();
            e.Property(p => p.QualityTestCode).IsRequired().HasMaxLength(40).HasColumnType("nvarchar(40)");
            e.Property(p => p.QualityTestVersion).IsRequired();
            e.Property(p => p.MeasurementKind).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            e.Property(p => p.ProductId).IsRequired();
            e.Property(p => p.BatchId);
            e.Property(p => p.LocationId);
            e.Property(p => p.SampledQuantity).IsRequired().HasColumnType("decimal(18,4)").HasDefaultValue(0m);
            e.Property(p => p.ExecutionStatus).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)").HasDefaultValue("Pending");
            e.Property(p => p.LineResult).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)").HasDefaultValue("Pending");
            e.Property(p => p.Notes).HasMaxLength(500).HasColumnType("nvarchar(500)");
            e.Property(p => p.CreatedAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.CreatedByUserId).IsRequired();
            e.Property(p => p.ModifiedAtUtc).HasColumnType("datetime2(7)");

            e.HasIndex(p => p.InspectionOrderId)
                .HasDatabaseName("IX_InspectionLines_InspectionOrderId");
            e.HasIndex(p => new { p.InspectionOrderId, p.QualityTestId, p.ProductId, p.BatchId })
                .IsUnique()
                .HasDatabaseName("UQ_InspectionLines_Order_Test_Product_Batch");
            e.HasIndex(p => p.ProductId).HasDatabaseName("IX_InspectionLines_ProductId");

            e.HasOne(l => l.InspectionOrder)
                .WithMany(o => o.Lines)
                .HasForeignKey(l => l.InspectionOrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    /// <summary>
    /// Configures the TestExecution entity mapping, constraints, indexes, and relationships.
    /// </summary>
    private static void ConfigureTestExecution(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TestExecution>(e =>
        {
            e.ToTable("TestExecutions", "quality");
            e.HasKey(p => p.Id).HasName("PK_TestExecutions");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.InspectionOrderId).IsRequired();
            e.Property(p => p.InspectionLineId).IsRequired();
            e.Property(p => p.QualityTestId).IsRequired();
            e.Property(p => p.MeasurementKindSnapshot).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            e.Property(p => p.NumericValue).HasColumnType("decimal(18,6)");
            e.Property(p => p.BooleanValue);
            e.Property(p => p.VisualPassed);
            e.Property(p => p.Outcome).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            e.Property(p => p.Notes).HasMaxLength(2000).HasColumnType("nvarchar(2000)");
            e.Property(p => p.ExecutedAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.ExecutedByUserId).IsRequired();

            e.HasIndex(p => new { p.InspectionLineId, p.ExecutedAtUtc })
                .HasDatabaseName("IX_TestExecutions_LineId_ExecutedAt");
            e.HasIndex(p => p.InspectionOrderId).HasDatabaseName("IX_TestExecutions_InspectionOrderId");

            e.HasOne(t => t.InspectionLine)
                .WithMany(l => l.TestExecutions)
                .HasForeignKey(t => t.InspectionLineId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(t => t.InspectionOrder)
                .WithMany(o => o.TestExecutions)
                .HasForeignKey(t => t.InspectionOrderId)
                .OnDelete(DeleteBehavior.NoAction);
        });
    }

    /// <summary>
    /// Configures the QualityHold entity mapping, constraints, and indexes.
    /// </summary>
    private static void ConfigureQualityHold(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QualityHold>(e =>
        {
            e.ToTable("QualityHolds", "quality");
            e.HasKey(p => p.Id).HasName("PK_QualityHolds");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.ProductId).IsRequired();
            e.Property(p => p.BatchId).IsRequired();
            e.Property(p => p.WarehouseId).IsRequired();
            e.Property(p => p.LocationId);
            e.Property(p => p.Reason).IsRequired().HasMaxLength(200).HasColumnType("nvarchar(200)");
            e.Property(p => p.InspectionOrderId);
            e.Property(p => p.Notes).HasMaxLength(2000).HasColumnType("nvarchar(2000)");
            e.Property(p => p.Status).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)").HasDefaultValue("Active");
            e.Property(p => p.PlacedAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.PlacedByUserId).IsRequired();
            e.Property(p => p.ReleasedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.ReleaseReason).HasMaxLength(500).HasColumnType("nvarchar(500)");

            e.HasIndex(p => new { p.ProductId, p.BatchId, p.WarehouseId, p.LocationId })
                .IsUnique()
                .HasDatabaseName("UQ_QualityHolds_ActiveTuple")
                .HasFilter("[Status] = 'Active'");
            e.HasIndex(p => new { p.Status, p.PlacedAtUtc })
                .HasDatabaseName("IX_QualityHolds_Status_PlacedAt");
            e.HasIndex(p => p.ProductId).HasDatabaseName("IX_QualityHolds_ProductId");
            e.HasIndex(p => p.InspectionOrderId).HasDatabaseName("IX_QualityHolds_InspectionOrderId");
        });
    }

    /// <summary>
    /// Configures the QualityEvent entity mapping, constraints, and indexes.
    /// </summary>
    private static void ConfigureQualityEvent(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QualityEvent>(e =>
        {
            e.ToTable("QualityEvents", "quality");
            e.HasKey(p => p.Id).HasName("PK_QualityEvents");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.EventType).IsRequired().HasMaxLength(50).HasColumnType("nvarchar(50)");
            e.Property(p => p.EntityType).IsRequired().HasMaxLength(50).HasColumnType("nvarchar(50)");
            e.Property(p => p.EntityId).IsRequired();
            e.Property(p => p.UserId).IsRequired();
            e.Property(p => p.OccurredAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.InspectionOrderNumber).HasMaxLength(30).HasColumnType("nvarchar(30)");
            e.Property(p => p.QualityTestCode).HasMaxLength(40).HasColumnType("nvarchar(40)");
            e.Property(p => p.CorrelationId).HasMaxLength(36).HasColumnType("nvarchar(36)");
            e.Property(p => p.Payload).HasColumnType("nvarchar(max)");

            e.HasIndex(p => p.OccurredAtUtc).HasDatabaseName("IX_QualityEvents_OccurredAt");
            e.HasIndex(p => new { p.EntityType, p.EntityId }).HasDatabaseName("IX_QualityEvents_EntityType_EntityId");
            e.HasIndex(p => p.EventType).HasDatabaseName("IX_QualityEvents_EventType");
            e.HasIndex(p => p.InspectionOrderNumber).HasDatabaseName("IX_QualityEvents_InspectionOrderNumber");
            e.HasIndex(p => p.CorrelationId)
                .HasDatabaseName("IX_QualityEvents_CorrelationId")
                .HasFilter("[CorrelationId] IS NOT NULL");
        });
    }

    /// <summary>
    /// Configures the <see cref="ProductQualityTestRequirement"/> entity mapping,
    /// constraints, and indexes per CHG-FEAT-010.
    /// </summary>
    private static void ConfigureProductQualityTestRequirement(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductQualityTestRequirement>(e =>
        {
            e.ToTable("ProductQualityTestRequirements", "quality");
            e.HasKey(p => p.Id).HasName("PK_ProductQualityTestRequirements");
            e.Property(p => p.Id).UseIdentityColumn();

            e.Property(p => p.ProductId).IsRequired();
            e.Property(p => p.QualityTestId).IsRequired();
            e.Property(p => p.RequiredOn).IsRequired().HasMaxLength(20).HasColumnType("nvarchar(20)");
            e.Property(p => p.IsActive).IsRequired().HasDefaultValue(true);
            e.Property(p => p.CreatedAtUtc).IsRequired().HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
            e.Property(p => p.CreatedByUserId).IsRequired();
            e.Property(p => p.DeactivatedAtUtc).HasColumnType("datetime2(7)");
            e.Property(p => p.DeactivatedByUserId);

            e.HasOne(p => p.QualityTest)
                .WithMany()
                .HasForeignKey(p => p.QualityTestId)
                .OnDelete(DeleteBehavior.NoAction);

            e.HasIndex(p => new { p.ProductId, p.QualityTestId })
                .IsUnique()
                .HasDatabaseName("UQ_ProductQualityTestRequirements_Product_Test_Active")
                .HasFilter("[IsActive] = 1");
            e.HasIndex(p => p.ProductId)
                .HasDatabaseName("IX_ProductQualityTestRequirements_ProductId");
            e.HasIndex(p => p.QualityTestId)
                .HasDatabaseName("IX_ProductQualityTestRequirements_QualityTestId");
        });
    }
}
