using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Warehouse.Common.Models;
using Warehouse.Auth.AspNetCore.Authorization;
using Warehouse.Infrastructure.Controllers;
using Warehouse.Quality.API.Interfaces;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Controllers;

/// <summary>
/// Handles inspection order lifecycle operations, lines, and status transitions (SDD-QUAL-001).
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/inspection-orders")]
[Authorize]
public sealed class InspectionOrdersController : BaseApiController
{
    private readonly IInspectionOrderService _orderService;

    /// <summary>Initializes a new instance with the specified service.</summary>
    public InspectionOrdersController(IInspectionOrderService orderService)
    {
        _orderService = orderService;
    }

    /// <summary>Creates a new inspection order (Draft).</summary>
    [HttpPost]
    [RequirePermission("quality-inspections:create")]
    [ProducesResponseType(typeof(InspectionOrderDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CreateAsync([FromBody] CreateInspectionOrderRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<InspectionOrderDetailDto> result = await _orderService.CreateAsync(request, userId, cancellationToken);
        return ToCreatedResult(result, "GetInspectionOrderById", dto => new { id = dto.Id });
    }

    /// <summary>Lists/searches inspection orders.</summary>
    [HttpGet]
    [RequirePermission("quality-inspections:read")]
    [ProducesResponseType(typeof(PaginatedResponse<InspectionOrderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchAsync([FromQuery] SearchInspectionOrdersRequest request, CancellationToken cancellationToken)
    {
        Result<PaginatedResponse<InspectionOrderDto>> result = await _orderService.SearchAsync(request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Gets an inspection order by ID.</summary>
    [HttpGet("{id:int}", Name = "GetInspectionOrderById")]
    [RequirePermission("quality-inspections:read")]
    [ProducesResponseType(typeof(InspectionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        Result<InspectionOrderDetailDto> result = await _orderService.GetByIdAsync(id, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Updates the inspection order header (Draft only).</summary>
    [HttpPut("{id:int}")]
    [RequirePermission("quality-inspections:update")]
    [ProducesResponseType(typeof(InspectionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateHeaderAsync(int id, [FromBody] UpdateInspectionOrderRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<InspectionOrderDetailDto> result = await _orderService.UpdateHeaderAsync(id, request, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Adds an inspection line to a Draft order.</summary>
    [HttpPost("{orderId:int}/lines")]
    [RequirePermission("quality-inspections:update")]
    [ProducesResponseType(typeof(InspectionLineDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddLineAsync(int orderId, [FromBody] AddInspectionLineRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<InspectionLineDto> result = await _orderService.AddLineAsync(orderId, request, userId, cancellationToken);
        return ToCreatedResult(result, "GetInspectionOrderById", _ => new { id = orderId });
    }

    /// <summary>Updates an inspection line (Draft only).</summary>
    [HttpPut("{orderId:int}/lines/{lineId:int}")]
    [RequirePermission("quality-inspections:update")]
    [ProducesResponseType(typeof(InspectionLineDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateLineAsync(int orderId, int lineId, [FromBody] UpdateInspectionLineRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<InspectionLineDto> result = await _orderService.UpdateLineAsync(orderId, lineId, request, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Removes an inspection line (Draft only).</summary>
    [HttpDelete("{orderId:int}/lines/{lineId:int}")]
    [RequirePermission("quality-inspections:update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RemoveLineAsync(int orderId, int lineId, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result result = await _orderService.RemoveLineAsync(orderId, lineId, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Transitions Draft -> InProgress.</summary>
    [HttpPost("{id:int}/start")]
    [RequirePermission("quality-inspections:update")]
    [ProducesResponseType(typeof(InspectionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> StartAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<InspectionOrderDetailDto> result = await _orderService.StartAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Transitions InProgress -> Completed.</summary>
    [HttpPost("{id:int}/complete")]
    [RequirePermission("quality-inspections:update")]
    [ProducesResponseType(typeof(InspectionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CompleteAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<InspectionOrderDetailDto> result = await _orderService.CompleteAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Transitions Completed -> Closed.</summary>
    [HttpPost("{id:int}/close")]
    [RequirePermission("quality-inspections:update")]
    [ProducesResponseType(typeof(InspectionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CloseAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<InspectionOrderDetailDto> result = await _orderService.CloseAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Cancels the inspection order (Draft / InProgress with no executions).</summary>
    [HttpPost("{id:int}/cancel")]
    [RequirePermission("quality-inspections:cancel")]
    [ProducesResponseType(typeof(InspectionOrderDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<InspectionOrderDetailDto> result = await _orderService.CancelAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }
}
