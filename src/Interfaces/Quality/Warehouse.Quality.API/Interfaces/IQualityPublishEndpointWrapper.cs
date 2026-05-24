using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Quality.API.Interfaces;

/// <summary>
/// Fire-and-forget MassTransit publishing wrapper for the Quality domain events. All methods
/// catch transport exceptions internally and log them — they never throw to the caller, so a
/// publish failure does not roll back the surrounding database transaction.
/// </summary>
public interface IQualityPublishEndpointWrapper
{
    /// <summary>Publishes <see cref="QualityInspectionCreatedEvent"/> for the given order.</summary>
    Task PublishInspectionCreatedAsync(InspectionOrder order, int userId, CancellationToken cancellationToken);

    /// <summary>Publishes <see cref="QualityInspectionCompletedEvent"/> for the given order.</summary>
    Task PublishInspectionCompletedAsync(InspectionOrder order, int lineCount, int failedLineCount, int userId, CancellationToken cancellationToken);

    /// <summary>Publishes <see cref="QualityInspectionFailedEvent"/> when the aggregate result is Failed/Inconclusive.</summary>
    Task PublishInspectionFailedAsync(InspectionOrder order, IReadOnlyList<QualityInspectionFailedLine> failedSnapshots, CancellationToken cancellationToken);

    /// <summary>Publishes <see cref="QualityHoldPlacedEvent"/>.</summary>
    Task PublishHoldPlacedAsync(QualityHold hold, CancellationToken cancellationToken);

    /// <summary>Publishes <see cref="QualityHoldReleasedEvent"/>.</summary>
    Task PublishHoldReleasedAsync(QualityHold hold, CancellationToken cancellationToken);
}
