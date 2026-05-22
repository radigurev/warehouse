using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Interfaces;

/// <summary>
/// Defines production event history operations: record and search.
/// </summary>
public interface IProductionEventService
{
    /// <summary>
    /// Records an immutable production event and publishes <c>ProductionEventOccurredEvent</c>.
    /// </summary>
    Task RecordEventAsync(
        string eventType,
        string entityType,
        int entityId,
        int userId,
        string? payload,
        CancellationToken cancellationToken,
        string? moNumber = null,
        string? workCenterName = null);

    /// <summary>
    /// Searches production events with filters and pagination.
    /// </summary>
    Task<Result<PaginatedResponse<ProductionEventDto>>> SearchAsync(
        SearchProductionEventsRequest request,
        CancellationToken cancellationToken);
}
