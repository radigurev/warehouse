using MassTransit;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.Models;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.DBModel;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Consumers;

/// <summary>
/// Consumes <see cref="GoodsReceiptCompletedEvent"/> from Purchasing.API and creates one
/// <c>InspectionOrder</c> per receipt when one or more received products have an active
/// required test. Idempotent via <c>SourceEventId</c>.
/// <para>Specification: SDD-QUAL-001 §2.2.4, §2.2.5. Mirrors the CHG-FEAT-008 pattern.</para>
/// </summary>
public sealed class GoodsReceiptCompletedEventConsumer : IConsumer<GoodsReceiptCompletedEvent>
{
    private readonly IInspectionOrderService _orderService;
    private readonly QualityDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly ILogger<GoodsReceiptCompletedEventConsumer> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public GoodsReceiptCompletedEventConsumer(
        IInspectionOrderService orderService,
        QualityDbContext db,
        IConfiguration configuration,
        ILogger<GoodsReceiptCompletedEventConsumer> logger)
    {
        _orderService = orderService;
        _db = db;
        _configuration = configuration;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<GoodsReceiptCompletedEvent> context)
    {
        GoodsReceiptCompletedEvent evt = context.Message;

        using IDisposable? scope = _logger.BeginScope(BuildLogScope(evt));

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
            evt.Lines, evt.LocationId, context.CancellationToken).ConfigureAwait(false);

        if (initialLines.Count == 0)
        {
            _logger.LogInformation(
                "No active quality-test requirements for any line on GoodsReceipt {GoodsReceiptNumber}; skipping inspection order.",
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
    /// Builds one inspection line per received product and active required test for goods receipts.
    /// </summary>
    private async Task<IReadOnlyList<AddInspectionLineRequest>> BuildInitialLinesAsync(
        IReadOnlyList<GoodsReceiptCompletedLine> lines,
        int? locationId,
        CancellationToken cancellationToken)
    {
        List<AddInspectionLineRequest> initial = new();
        foreach (GoodsReceiptCompletedLine line in lines.DistinctBy(l => l.ProductId))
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
