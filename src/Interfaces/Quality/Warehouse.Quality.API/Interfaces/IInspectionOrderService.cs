using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Interfaces;

/// <summary>
/// Defines inspection order CRUD, line management, and status-transition operations
/// (SDD-QUAL-001 §2.2).
/// </summary>
public interface IInspectionOrderService
{
    /// <summary>Creates a new inspection order (Manual trigger by default; consumers pass other values).</summary>
    Task<Result<InspectionOrderDetailDto>> CreateAsync(CreateInspectionOrderRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>
    /// Internal API for consumer-driven creation with explicit source-event idempotency key.
    /// </summary>
    Task<Result<InspectionOrderDetailDto>> CreateFromConsumerAsync(
        CreateInspectionOrderRequest request,
        string sourceEventId,
        IReadOnlyList<AddInspectionLineRequest> initialLines,
        bool autoStart,
        int userId,
        CancellationToken cancellationToken);

    /// <summary>Gets an inspection order by ID with lines.</summary>
    Task<Result<InspectionOrderDetailDto>> GetByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>Searches inspection orders with filters and pagination.</summary>
    Task<Result<PaginatedResponse<InspectionOrderDto>>> SearchAsync(SearchInspectionOrdersRequest request, CancellationToken cancellationToken);

    /// <summary>Updates order header (Draft only).</summary>
    Task<Result<InspectionOrderDetailDto>> UpdateHeaderAsync(int id, UpdateInspectionOrderRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Adds a line to a Draft order.</summary>
    Task<Result<InspectionLineDto>> AddLineAsync(int orderId, AddInspectionLineRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Updates a line on a Draft order.</summary>
    Task<Result<InspectionLineDto>> UpdateLineAsync(int orderId, int lineId, UpdateInspectionLineRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Removes a line from a Draft order.</summary>
    Task<Result> RemoveLineAsync(int orderId, int lineId, int userId, CancellationToken cancellationToken);

    /// <summary>Transitions Draft -> InProgress.</summary>
    Task<Result<InspectionOrderDetailDto>> StartAsync(int id, int userId, CancellationToken cancellationToken);

    /// <summary>Transitions InProgress -> Completed and computes aggregate result.</summary>
    Task<Result<InspectionOrderDetailDto>> CompleteAsync(int id, int userId, CancellationToken cancellationToken);

    /// <summary>Transitions Completed -> Closed.</summary>
    Task<Result<InspectionOrderDetailDto>> CloseAsync(int id, int userId, CancellationToken cancellationToken);

    /// <summary>Transitions Draft / InProgress (no executions) -> Cancelled.</summary>
    Task<Result<InspectionOrderDetailDto>> CancelAsync(int id, int userId, CancellationToken cancellationToken);
}
