using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Warehouse.Common.Models;
using Warehouse.Auth.AspNetCore.Authorization;
using Warehouse.Infrastructure.Controllers;
using Warehouse.Production.API.Interfaces;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Controllers;

/// <summary>
/// Handles production order lifecycle operations and line management.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/production-orders")]
[Authorize]
public sealed class ProductionOrdersController : BaseApiController
{
    private readonly IProductionOrderService _orderService;

    /// <summary>Initializes a new instance with the specified production order service.</summary>
    public ProductionOrdersController(IProductionOrderService orderService)
    {
        _orderService = orderService;
    }

    /// <summary>Creates a new production order (auto-populates lines from the BOM).</summary>
    [HttpPost]
    [RequirePermission("production-orders:create")]
    [ProducesResponseType(typeof(ProductionOrderDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CreateAsync([FromBody] CreateProductionOrderRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<ProductionOrderDetailDto> result = await _orderService.CreateAsync(request, userId, cancellationToken);
        return ToCreatedResult(result, "GetProductionOrderById", dto => new { id = dto.Id });
    }

    /// <summary>Lists production orders with filters and pagination.</summary>
    [HttpGet]
    [RequirePermission("production-orders:read")]
    [ProducesResponseType(typeof(PaginatedResponse<ProductionOrderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchAsync([FromQuery] SearchProductionOrdersRequest request, CancellationToken cancellationToken)
    {
        Result<PaginatedResponse<ProductionOrderDto>> result = await _orderService.SearchAsync(request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Gets a production order by ID with lines and progress.</summary>
    [HttpGet("{id:int}", Name = "GetProductionOrderById")]
    [RequirePermission("production-orders:read")]
    [ProducesResponseType(typeof(ProductionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        Result<ProductionOrderDetailDto> result = await _orderService.GetByIdAsync(id, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Updates MO header fields (Draft only).</summary>
    [HttpPut("{id:int}")]
    [RequirePermission("production-orders:update")]
    [ProducesResponseType(typeof(ProductionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateHeaderAsync(int id, [FromBody] UpdateProductionOrderHeaderRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<ProductionOrderDetailDto> result = await _orderService.UpdateHeaderAsync(id, request, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Transitions Draft -> Released.</summary>
    [HttpPost("{id:int}/release")]
    [RequirePermission("production-orders:update")]
    [ProducesResponseType(typeof(ProductionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReleaseAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<ProductionOrderDetailDto> result = await _orderService.ReleaseAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Transitions Released -> InProgress.</summary>
    [HttpPost("{id:int}/start")]
    [RequirePermission("production-orders:update")]
    [ProducesResponseType(typeof(ProductionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> StartAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<ProductionOrderDetailDto> result = await _orderService.StartAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Transitions InProgress -> Completed.</summary>
    [HttpPost("{id:int}/complete")]
    [RequirePermission("production-orders:update")]
    [ProducesResponseType(typeof(ProductionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CompleteAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<ProductionOrderDetailDto> result = await _orderService.CompleteAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Transitions Completed -> Closed.</summary>
    [HttpPost("{id:int}/close")]
    [RequirePermission("production-orders:update")]
    [ProducesResponseType(typeof(ProductionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CloseAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<ProductionOrderDetailDto> result = await _orderService.CloseAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Cancels the order (Draft or Released, with no movements recorded).</summary>
    [HttpPost("{id:int}/cancel")]
    [RequirePermission("production-orders:update")]
    [ProducesResponseType(typeof(ProductionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<ProductionOrderDetailDto> result = await _orderService.CancelAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Adds an Input line to a Draft production order.</summary>
    [HttpPost("{moId:int}/lines")]
    [RequirePermission("production-orders:update")]
    [ProducesResponseType(typeof(ProductionOrderLineDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddLineAsync(int moId, [FromBody] CreateProductionOrderLineRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<ProductionOrderLineDto> result = await _orderService.AddLineAsync(moId, request, userId, cancellationToken);
        return ToCreatedResult(result, "GetProductionOrderById", _ => new { id = moId });
    }

    /// <summary>Updates a line's planned quantity / notes (Draft only).</summary>
    [HttpPut("{moId:int}/lines/{lineId:int}")]
    [RequirePermission("production-orders:update")]
    [ProducesResponseType(typeof(ProductionOrderLineDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateLineAsync(int moId, int lineId, [FromBody] UpdateProductionOrderLineRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<ProductionOrderLineDto> result = await _orderService.UpdateLineAsync(moId, lineId, request, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Removes an Input line (Draft only).</summary>
    [HttpDelete("{moId:int}/lines/{lineId:int}")]
    [RequirePermission("production-orders:update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RemoveLineAsync(int moId, int lineId, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result result = await _orderService.RemoveLineAsync(moId, lineId, userId, cancellationToken);
        return ToActionResult(result);
    }
}
