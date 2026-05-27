using MassTransit;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Quality.API.Services;

/// <summary>
/// Default <see cref="IQualityPublishEndpointWrapper"/> backed by MassTransit.
/// </summary>
public sealed class QualityPublishEndpointWrapper : IQualityPublishEndpointWrapper
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;
    private readonly ILogger<QualityPublishEndpointWrapper> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public QualityPublishEndpointWrapper(
        IPublishEndpoint publishEndpoint,
        ICorrelationIdAccessor correlationIdAccessor,
        ILogger<QualityPublishEndpointWrapper> logger)
    {
        _publishEndpoint = publishEndpoint;
        _correlationIdAccessor = correlationIdAccessor;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task PublishInspectionCreatedAsync(InspectionOrder order, int userId, CancellationToken cancellationToken)
    {
        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new QualityInspectionCreatedEvent
            {
                InspectionOrderId = order.Id,
                InspectionOrderNumber = order.InspectionOrderNumber,
                TriggerSource = order.TriggerSource,
                SourceReferenceType = order.SourceReferenceType,
                SourceReferenceId = order.SourceReferenceId,
                WarehouseId = order.WarehouseId,
                CreatedByUserId = userId,
                CreatedAtUtc = order.CreatedAtUtc
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish QualityInspectionCreatedEvent for {InspectionOrderNumber}", order.InspectionOrderNumber);
        }
    }

    /// <inheritdoc />
    public async Task PublishInspectionCompletedAsync(InspectionOrder order, int lineCount, int failedLineCount, int userId, CancellationToken cancellationToken)
    {
        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new QualityInspectionCompletedEvent
            {
                InspectionOrderId = order.Id,
                InspectionOrderNumber = order.InspectionOrderNumber,
                Result = order.AggregateResult,
                LineCount = lineCount,
                FailedLineCount = failedLineCount,
                CompletedByUserId = userId,
                CompletedAtUtc = order.CompletedAtUtc ?? DateTime.UtcNow
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish QualityInspectionCompletedEvent for {InspectionOrderNumber}", order.InspectionOrderNumber);
        }
    }

    /// <inheritdoc />
    public async Task PublishInspectionFailedAsync(InspectionOrder order, IReadOnlyList<QualityInspectionFailedLine> failedSnapshots, CancellationToken cancellationToken)
    {
        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new QualityInspectionFailedEvent
            {
                InspectionOrderId = order.Id,
                InspectionOrderNumber = order.InspectionOrderNumber,
                Result = order.AggregateResult,
                FailedLineSnapshots = failedSnapshots,
                CompletedAtUtc = order.CompletedAtUtc ?? DateTime.UtcNow
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish QualityInspectionFailedEvent for {InspectionOrderNumber}", order.InspectionOrderNumber);
        }
    }

    /// <inheritdoc />
    public async Task PublishHoldPlacedAsync(QualityHold hold, CancellationToken cancellationToken)
    {
        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new QualityHoldPlacedEvent
            {
                QualityHoldId = hold.Id,
                ProductId = hold.ProductId,
                BatchId = hold.BatchId,
                WarehouseId = hold.WarehouseId,
                LocationId = hold.LocationId,
                Reason = hold.Reason,
                InspectionOrderId = hold.InspectionOrderId,
                PlacedByUserId = hold.PlacedByUserId,
                PlacedAtUtc = hold.PlacedAtUtc
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish QualityHoldPlacedEvent for hold {HoldId}", hold.Id);
        }
    }

    /// <inheritdoc />
    public async Task PublishHoldReleasedAsync(QualityHold hold, CancellationToken cancellationToken)
    {
        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new QualityHoldReleasedEvent
            {
                QualityHoldId = hold.Id,
                ProductId = hold.ProductId,
                BatchId = hold.BatchId,
                WarehouseId = hold.WarehouseId,
                LocationId = hold.LocationId,
                Reason = hold.Reason,
                InspectionOrderId = hold.InspectionOrderId,
                PlacedByUserId = hold.PlacedByUserId,
                PlacedAtUtc = hold.PlacedAtUtc,
                ReleasedByUserId = hold.ReleasedByUserId ?? 0,
                ReleasedAtUtc = hold.ReleasedAtUtc ?? DateTime.UtcNow,
                ReleaseReason = hold.ReleaseReason
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish QualityHoldReleasedEvent for hold {HoldId}", hold.Id);
        }
    }
}
