using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Warehouse.Mapping.Profiles.Quality;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.DBModel;
using Warehouse.Quality.DBModel.Models;

namespace Warehouse.Quality.API.Tests.Fixtures;

/// <summary>
/// Base class for quality domain unit tests. Provides a fresh InMemory database and a real
/// AutoMapper configured with the quality mapping profile per test.
/// <para>Links to specification SDD-QUAL-001.</para>
/// </summary>
public abstract class QualityTestBase
{
    /// <summary>
    /// Gets the InMemory EF Core context for the current test.
    /// </summary>
    protected QualityDbContext Context { get; private set; } = null!;

    /// <summary>
    /// Gets the pre-configured AutoMapper instance with the quality mapping profile.
    /// </summary>
    protected IMapper Mapper { get; private set; } = null!;

    /// <summary>
    /// Initializes a fresh InMemory DbContext and AutoMapper instance per test.
    /// </summary>
    [SetUp]
    public virtual void SetUp()
    {
        DbContextOptions<QualityDbContext> options = new DbContextOptionsBuilder<QualityDbContext>()
            .UseInMemoryDatabase(databaseName: $"QualityTest_{Guid.NewGuid()}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        Context = new QualityDbContext(options);

        MapperConfiguration config = new(cfg =>
        {
            cfg.AddProfile<QualityMappingProfile>();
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
    /// Seeds a quality test with the supplied parameters and saves it.
    /// </summary>
    protected async Task<QualityTest> SeedQualityTestAsync(
        string code = "QT-TEST-001",
        int version = 1,
        string name = "Sample Quality Test",
        string measurementKind = QualityMeasurementKind.Numeric,
        string? acceptanceCriteriaJson = null,
        string status = QualityTestStatus.Active,
        string? unitOfMeasure = "EA")
    {
        QualityTest test = new()
        {
            Code = code,
            Version = version,
            Name = name,
            MeasurementKind = measurementKind,
            UnitOfMeasure = unitOfMeasure,
            AcceptanceCriteriaJson = acceptanceCriteriaJson ?? DefaultCriteriaFor(measurementKind),
            Status = status,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        };
        Context.QualityTests.Add(test);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return test;
    }

    /// <summary>
    /// Seeds an inspection order with optional lines and saves it.
    /// </summary>
    protected async Task<InspectionOrder> SeedInspectionOrderAsync(
        string status = InspectionOrderStatus.Draft,
        string triggerSource = InspectionTriggerSource.Manual,
        int warehouseId = 1,
        string aggregateResult = TestExecutionOutcome.Pending,
        string? sourceEventId = null,
        string? sourceReferenceType = null,
        int? sourceReferenceId = null)
    {
        InspectionOrder order = new()
        {
            InspectionOrderNumber = $"QI-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString()[..4]}",
            TriggerSource = triggerSource,
            SourceReferenceType = sourceReferenceType,
            SourceReferenceId = sourceReferenceId,
            SourceEventId = sourceEventId,
            WarehouseId = warehouseId,
            Status = status,
            AggregateResult = aggregateResult,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        };
        Context.InspectionOrders.Add(order);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return order;
    }

    /// <summary>
    /// Seeds an inspection line on the given order and saves it.
    /// </summary>
    protected async Task<InspectionLine> SeedInspectionLineAsync(
        InspectionOrder order,
        QualityTest test,
        int productId = 101,
        int? batchId = null,
        decimal sampledQuantity = 1m)
    {
        InspectionLine line = new()
        {
            InspectionOrderId = order.Id,
            QualityTestId = test.Id,
            QualityTestCode = test.Code,
            QualityTestVersion = test.Version,
            MeasurementKind = test.MeasurementKind,
            ProductId = productId,
            BatchId = batchId,
            SampledQuantity = sampledQuantity,
            ExecutionStatus = InspectionLineExecutionStatus.Pending,
            LineResult = TestExecutionOutcome.Pending,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        };
        Context.InspectionLines.Add(line);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return line;
    }

    /// <summary>
    /// Seeds a test execution against the given inspection line and saves it.
    /// </summary>
    protected async Task<TestExecution> SeedTestExecutionAsync(
        InspectionOrder order,
        InspectionLine line,
        string outcome = TestExecutionOutcome.Passed,
        decimal? numericValue = null,
        bool? booleanValue = null,
        bool? visualPassed = null,
        DateTime? executedAtUtc = null,
        string? notes = null)
    {
        TestExecution execution = new()
        {
            InspectionOrderId = order.Id,
            InspectionLineId = line.Id,
            QualityTestId = line.QualityTestId,
            MeasurementKindSnapshot = line.MeasurementKind,
            NumericValue = numericValue,
            BooleanValue = booleanValue,
            VisualPassed = visualPassed,
            Outcome = outcome,
            Notes = notes,
            ExecutedAtUtc = executedAtUtc ?? DateTime.UtcNow,
            ExecutedByUserId = 1
        };
        Context.TestExecutions.Add(execution);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return execution;
    }

    /// <summary>
    /// Seeds a quality hold and saves it.
    /// </summary>
    protected async Task<QualityHold> SeedQualityHoldAsync(
        int productId = 101,
        int batchId = 201,
        int warehouseId = 1,
        int? locationId = null,
        string status = QualityHoldStatus.Active,
        string reason = "Routine sampling failed")
    {
        QualityHold hold = new()
        {
            ProductId = productId,
            BatchId = batchId,
            WarehouseId = warehouseId,
            LocationId = locationId,
            Reason = reason,
            Status = status,
            PlacedAtUtc = DateTime.UtcNow,
            PlacedByUserId = 1
        };
        Context.QualityHolds.Add(hold);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return hold;
    }

    /// <summary>
    /// Seeds an active <see cref="ProductQualityTestRequirement"/> mapping linking the
    /// supplied product to the supplied quality test (CHG-FEAT-010). Used by consumer
    /// tests to make the per-product requirements join return at least one row so the
    /// new short-circuit (B26 / B27) does not suppress the inspection order.
    /// </summary>
    protected async Task<ProductQualityTestRequirement> SeedProductTestRequirementAsync(
        int productId,
        int qualityTestId,
        string requiredOn = QualityTestRequirementScope.Both,
        bool isActive = true)
    {
        ProductQualityTestRequirement row = new()
        {
            ProductId = productId,
            QualityTestId = qualityTestId,
            RequiredOn = requiredOn,
            IsActive = isActive,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        };
        Context.ProductQualityTestRequirements.Add(row);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return row;
    }

    /// <summary>
    /// Returns a syntactically valid acceptance-criteria payload for the supplied kind.
    /// </summary>
    protected static string DefaultCriteriaFor(string measurementKind)
    {
        return measurementKind switch
        {
            QualityMeasurementKind.Numeric => "{\"min\":0,\"max\":100}",
            QualityMeasurementKind.Boolean => "{\"expectedValue\":true}",
            QualityMeasurementKind.Visual => "{}",
            _ => "{}"
        };
    }
}
