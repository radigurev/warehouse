using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Interfaces;

/// <summary>
/// Defines production order lifecycle operations: CRUD, lines, status transitions.
/// </summary>
public interface IProductionOrderService
{
    /// <summary>Creates a new MO and auto-populates lines from the BOM.</summary>
    Task<Result<ProductionOrderDetailDto>> CreateAsync(CreateProductionOrderRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Gets a production order by ID with lines.</summary>
    Task<Result<ProductionOrderDetailDto>> GetByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>Searches production orders with filters and pagination.</summary>
    Task<Result<PaginatedResponse<ProductionOrderDto>>> SearchAsync(SearchProductionOrdersRequest request, CancellationToken cancellationToken);

    /// <summary>Updates MO header (Draft only).</summary>
    Task<Result<ProductionOrderDetailDto>> UpdateHeaderAsync(int id, UpdateProductionOrderHeaderRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Adds an Input line (Draft only).</summary>
    Task<Result<ProductionOrderLineDto>> AddLineAsync(int moId, CreateProductionOrderLineRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Updates a line's planned quantity / notes (Draft only).</summary>
    Task<Result<ProductionOrderLineDto>> UpdateLineAsync(int moId, int lineId, UpdateProductionOrderLineRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Removes an Input line (Draft only; output line cannot be removed).</summary>
    Task<Result> RemoveLineAsync(int moId, int lineId, int userId, CancellationToken cancellationToken);

    /// <summary>Transitions Draft -> Released.</summary>
    Task<Result<ProductionOrderDetailDto>> ReleaseAsync(int id, int userId, CancellationToken cancellationToken);

    /// <summary>Transitions Released -> InProgress.</summary>
    Task<Result<ProductionOrderDetailDto>> StartAsync(int id, int userId, CancellationToken cancellationToken);

    /// <summary>Transitions InProgress -> Completed.</summary>
    Task<Result<ProductionOrderDetailDto>> CompleteAsync(int id, int userId, CancellationToken cancellationToken);

    /// <summary>Transitions Completed -> Closed.</summary>
    Task<Result<ProductionOrderDetailDto>> CloseAsync(int id, int userId, CancellationToken cancellationToken);

    /// <summary>Transitions Draft or Released -> Cancelled (no consumption / output recorded).</summary>
    Task<Result<ProductionOrderDetailDto>> CancelAsync(int id, int userId, CancellationToken cancellationToken);
}
