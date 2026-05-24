using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Interfaces;

/// <summary>
/// Defines quality event recording and search operations (SDD-QUAL-001 §2.5).
/// </summary>
public interface IQualityEventService
{
    /// <summary>
    /// Persists an immutable <c>QualityEvent</c> row and fire-and-forget publishes
    /// <c>QualityEventOccurredEvent</c> for the EventLog service.
    /// </summary>
    Task RecordEventAsync(
        string eventType,
        string entityType,
        int entityId,
        int userId,
        string? payload,
        CancellationToken cancellationToken,
        string? inspectionOrderNumber = null,
        string? qualityTestCode = null);

    /// <summary>Searches quality events with filters and pagination.</summary>
    Task<Result<PaginatedResponse<QualityEventDto>>> SearchAsync(
        SearchQualityEventsRequest request,
        CancellationToken cancellationToken);
}
