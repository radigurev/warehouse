using MassTransit;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.Models;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.DBModel;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Consumers;

/// <summary>
/// Consumes <see cref="ProductionOutputEvent"/> from Production.API and creates one
/// <c>InspectionOrder</c> per production output where the produced product carries
/// <c>RequiresInspection = true</c>. Idempotent via <c>SourceEventId</c>.
/// <para>Specification: SDD-QUAL-001 §2.2.4, §2.2.5.</para>
/// </summary>
public sealed class ProductionOutputInspectionConsumer : IConsumer<ProductionOutputEvent>
{
    private readonly IInspectionOrderService _orderService;
    private readonly IInventoryClient _inventoryClient;
    private readonly QualityDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ProductionOutputInspectionConsumer> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public ProductionOutputInspectionConsumer(
        IInspectionOrderService orderService,
        IInventoryClient inventoryClient,
        QualityDbContext db,
        IConfiguration configuration,
        ILogger<ProductionOutputInspectionConsumer> logger)
    {
        _orderService = orderService;
        _inventoryClient = inventoryClient;
        _db = db;
        _configuration = configuration;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<ProductionOutputEvent> context)
    {
        ProductionOutputEvent evt = context.Message;

        using IDisposable? scope = _logger.BeginScope(BuildLogScope(evt));

        Result<ProductDetailDto> productResult = await _inventoryClient
            .GetProductByIdAsync(evt.ProductId, context.CancellationToken).ConfigureAwait(false);
        if (!productResult.IsSuccess)
        {
            _logger.LogWarning("Failed to resolve product {ProductId} for inspection check: {ErrorCode}", evt.ProductId, productResult.ErrorCode);
            return;
        }

        if (!productResult.Value!.RequiresInspection)
        {
            _logger.LogDebug("Product {ProductId} does not require inspection; skipping.", evt.ProductId);
            return;
        }

        CreateInspectionOrderRequest orderRequest = new()
        {
            TriggerSource = InspectionTriggerSource.ProductionOutput,
            SourceReferenceType = InspectionSourceReferenceType.ProductionOrder,
            SourceReferenceId = evt.ProductionOrderId,
            SourceReferenceNumber = evt.ProductionOrderNumber,
            WarehouseId = evt.WarehouseId,
            Notes = $"Auto-created from production output {evt.ProductionOutputId} on MO {evt.ProductionOrderNumber}."
        };

        string sourceEventId = $"ProductionOutput:{evt.ProductionOutputId}";
        IReadOnlyList<AddInspectionLineRequest> initialLines = await BuildInitialLinesAsync(
            evt, context.CancellationToken).ConfigureAwait(false);

        if (initialLines.Count == 0)
        {
            _logger.LogInformation(
                "No active quality-test requirements for Product {ProductId} on ProductionOutput {ProductionOutputId}; skipping inspection order.",
                evt.ProductId, evt.ProductionOutputId);
            return;
        }

        bool autoStart = _configuration.GetValue("Quality:AutoStartConsumerOrders", true);
        Result<InspectionOrderDetailDto> result = await _orderService.CreateFromConsumerAsync(
            orderRequest, sourceEventId, initialLines, autoStart, userId: evt.ProducedByUserId, context.CancellationToken).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            _logger.LogError("Failed to auto-create inspection order for ProductionOutput {OutputId}: {ErrorCode} {ErrorMessage}",
                evt.ProductionOutputId, result.ErrorCode, result.ErrorMessage);
            throw new InvalidOperationException($"ProductionOutputInspectionConsumer failed: {result.ErrorCode} - {result.ErrorMessage}");
        }

        _logger.LogInformation("Auto-created inspection order {InspectionOrderNumber} for ProductionOutput {OutputId}",
            result.Value!.InspectionOrderNumber, evt.ProductionOutputId);
    }

    /// <summary>
    /// Builds the structured logging scope for this consumer invocation.
    /// </summary>
    private static Dictionary<string, object?> BuildLogScope(ProductionOutputEvent evt)
    {
        return new Dictionary<string, object?>
        {
            ["CorrelationId"] = evt.CorrelationId,
            ["ProductionOrderId"] = evt.ProductionOrderId,
            ["ProductionOrderNumber"] = evt.ProductionOrderNumber,
            ["ProductionOutputId"] = evt.ProductionOutputId
        };
    }

    /// <summary>
    /// Builds the initial inspection-line payload by joining the produced product
    /// against <c>ProductQualityTestRequirements</c> (active + scope matches
    /// <c>ProductionOutput</c> or <c>Both</c>) to <c>QualityTests</c>
    /// (<c>Status == Active</c>). The caller short-circuits the whole order when the
    /// result is empty. Per CHG-FEAT-010 B23/B24/B26.
    /// </summary>
    private async Task<IReadOnlyList<AddInspectionLineRequest>> BuildInitialLinesAsync(
        ProductionOutputEvent evt,
        CancellationToken cancellationToken)
    {
        List<int> matchedTestIds = await _db.ProductQualityTestRequirements
            .Where(r => r.ProductId == evt.ProductId
                && r.IsActive
                && (r.RequiredOn == QualityTestRequirementScope.ProductionOutput
                    || r.RequiredOn == QualityTestRequirementScope.Both)
                && r.QualityTest.Status == QualityTestStatus.Active)
            .Select(r => r.QualityTestId)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        List<AddInspectionLineRequest> initial = new();
        foreach (int testId in matchedTestIds)
        {
            initial.Add(new AddInspectionLineRequest
            {
                QualityTestId = testId,
                ProductId = evt.ProductId,
                BatchId = evt.BatchId,
                LocationId = evt.LocationId,
                SampledQuantity = 0m,
                Notes = $"Production output {evt.ProductionOutputId}"
            });
        }

        return initial;
    }
}
