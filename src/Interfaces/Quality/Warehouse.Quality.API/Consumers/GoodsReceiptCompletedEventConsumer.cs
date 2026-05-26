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
/// Consumes <see cref="GoodsReceiptCompletedEvent"/> from Purchasing.API and creates one
/// <c>InspectionOrder</c> per receipt when one or more receipt lines reference a product flagged
/// <c>RequiresInspection = true</c>. Idempotent via <c>SourceEventId</c>.
/// <para>Specification: SDD-QUAL-001 §2.2.4, §2.2.5. Mirrors the CHG-FEAT-008 pattern.</para>
/// </summary>
public sealed class GoodsReceiptCompletedEventConsumer : IConsumer<GoodsReceiptCompletedEvent>
{
    private readonly IInspectionOrderService _orderService;
    private readonly IInventoryClient _inventoryClient;
    private readonly QualityDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly ILogger<GoodsReceiptCompletedEventConsumer> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public GoodsReceiptCompletedEventConsumer(
        IInspectionOrderService orderService,
        IInventoryClient inventoryClient,
        QualityDbContext db,
        IConfiguration configuration,
        ILogger<GoodsReceiptCompletedEventConsumer> logger)
    {
        _orderService = orderService;
        _inventoryClient = inventoryClient;
        _db = db;
        _configuration = configuration;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<GoodsReceiptCompletedEvent> context)
    {
        GoodsReceiptCompletedEvent evt = context.Message;

        using IDisposable? scope = _logger.BeginScope(BuildLogScope(evt));

        IReadOnlyList<GoodsReceiptCompletedLine> inspectableLines =
            await ResolveInspectableLinesAsync(evt.Lines, context.CancellationToken).ConfigureAwait(false);

        if (inspectableLines.Count == 0)
        {
            _logger.LogDebug("No inspectable products on GoodsReceipt {GoodsReceiptNumber}; skipping.", evt.GoodsReceiptNumber);
            return;
        }

        CreateInspectionOrderRequest orderRequest = new()
        {
            TriggerSource = InspectionTriggerSource.GoodsReceipt,
            SourceReferenceType = InspectionSourceReferenceType.GoodsReceipt,
            SourceReferenceId = evt.GoodsReceiptId,
            SourceReferenceNumber = evt.GoodsReceiptNumber,
            WarehouseId = evt.WarehouseId,
            Notes = $"Auto-created from goods receipt {evt.GoodsReceiptNumber}."
        };

        string sourceEventId = $"GoodsReceipt:{evt.GoodsReceiptId}";
        IReadOnlyList<AddInspectionLineRequest> initialLines = await BuildInitialLinesAsync(
            inspectableLines, evt.LocationId, context.CancellationToken).ConfigureAwait(false);

        if (initialLines.Count == 0)
        {
            _logger.LogInformation(
                "No active quality-test requirements for any inspectable line on GoodsReceipt {GoodsReceiptNumber}; skipping inspection order.",
                evt.GoodsReceiptNumber);
            return;
        }

        bool autoStart = _configuration.GetValue("Quality:AutoStartConsumerOrders", true);
        Result<InspectionOrderDetailDto> result = await _orderService.CreateFromConsumerAsync(
            orderRequest, sourceEventId, initialLines, autoStart, userId: evt.ReceivedByUserId, context.CancellationToken).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            _logger.LogError("Failed to auto-create inspection order for GoodsReceipt {GoodsReceiptNumber}: {ErrorCode} {ErrorMessage}",
                evt.GoodsReceiptNumber, result.ErrorCode, result.ErrorMessage);
            throw new InvalidOperationException($"GoodsReceiptCompletedEventConsumer failed: {result.ErrorCode} - {result.ErrorMessage}");
        }

        _logger.LogInformation("Auto-created inspection order {InspectionOrderNumber} for GoodsReceipt {GoodsReceiptNumber}",
            result.Value!.InspectionOrderNumber, evt.GoodsReceiptNumber);
    }

    /// <summary>
    /// Builds the structured logging scope for this consumer invocation.
    /// </summary>
    private static Dictionary<string, object?> BuildLogScope(GoodsReceiptCompletedEvent evt)
    {
        return new Dictionary<string, object?>
        {
            ["CorrelationId"] = evt.CorrelationId,
            ["GoodsReceiptId"] = evt.GoodsReceiptId,
            ["GoodsReceiptNumber"] = evt.GoodsReceiptNumber
        };
    }

    /// <summary>
    /// Filters the receipt lines down to those whose product carries <c>RequiresInspection = true</c>.
    /// </summary>
    private async Task<IReadOnlyList<GoodsReceiptCompletedLine>> ResolveInspectableLinesAsync(
        IReadOnlyList<GoodsReceiptCompletedLine> lines,
        CancellationToken cancellationToken)
    {
        List<GoodsReceiptCompletedLine> inspectable = new();
        foreach (GoodsReceiptCompletedLine line in lines)
        {
            Result<ProductDetailDto> productResult = await _inventoryClient.GetProductByIdAsync(line.ProductId, cancellationToken).ConfigureAwait(false);
            if (!productResult.IsSuccess)
            {
                _logger.LogWarning("Failed to resolve product {ProductId} for inspection check: {ErrorCode}", line.ProductId, productResult.ErrorCode);
                continue;
            }

            if (productResult.Value!.RequiresInspection)
                inspectable.Add(line);
        }

        return inspectable;
    }

    /// <summary>
    /// Builds the initial inspection-line payload by joining each inspectable receipt
    /// line against <c>ProductQualityTestRequirements</c> (active + scope matches
    /// <c>GoodsReceipt</c> or <c>Both</c>) to <c>QualityTests</c> (<c>Status == Active</c>).
    /// Lines whose product has zero matching requirements are skipped silently; the
    /// caller decides whether to short-circuit the whole order when the result is empty.
    /// Per CHG-FEAT-010 B22/B24/B25/B27.
    /// </summary>
    private async Task<IReadOnlyList<AddInspectionLineRequest>> BuildInitialLinesAsync(
        IReadOnlyList<GoodsReceiptCompletedLine> inspectableLines,
        int? locationId,
        CancellationToken cancellationToken)
    {
        List<AddInspectionLineRequest> initial = new();
        foreach (GoodsReceiptCompletedLine line in inspectableLines)
        {
            List<int> matchedTestIds = await _db.ProductQualityTestRequirements
                .Where(r => r.ProductId == line.ProductId
                    && r.IsActive
                    && (r.RequiredOn == QualityTestRequirementScope.GoodsReceipt
                        || r.RequiredOn == QualityTestRequirementScope.Both)
                    && r.QualityTest.Status == QualityTestStatus.Active)
                .Select(r => r.QualityTestId)
                .ToListAsync(cancellationToken).ConfigureAwait(false);

            foreach (int testId in matchedTestIds)
            {
                initial.Add(new AddInspectionLineRequest
                {
                    QualityTestId = testId,
                    ProductId = line.ProductId,
                    BatchId = null,
                    LocationId = locationId,
                    SampledQuantity = 0m,
                    Notes = $"Receipt line {line.GoodsReceiptLineId}"
                });
            }
        }

        return initial;
    }
}
