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
/// Handles work-center CRUD operations.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/work-centers")]
[Authorize]
public sealed class WorkCentersController : BaseApiController
{
    private readonly IWorkCenterService _service;

    /// <summary>Initializes a new instance with the specified work center service.</summary>
    public WorkCentersController(IWorkCenterService service)
    {
        _service = service;
    }

    /// <summary>Creates a new work center.</summary>
    [HttpPost]
    [RequirePermission("work-centers:create")]
    [ProducesResponseType(typeof(WorkCenterDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAsync([FromBody] CreateWorkCenterRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<WorkCenterDto> result = await _service.CreateAsync(request, userId, cancellationToken);
        return ToCreatedResult(result, "GetWorkCenterById", dto => new { id = dto.Id });
    }

    /// <summary>Lists work centers with filters and pagination.</summary>
    [HttpGet]
    [RequirePermission("work-centers:read")]
    [ProducesResponseType(typeof(PaginatedResponse<WorkCenterDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchAsync([FromQuery] SearchWorkCentersRequest request, CancellationToken cancellationToken)
    {
        Result<PaginatedResponse<WorkCenterDto>> result = await _service.SearchAsync(request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Gets a work center by ID.</summary>
    [HttpGet("{id:int}", Name = "GetWorkCenterById")]
    [RequirePermission("work-centers:read")]
    [ProducesResponseType(typeof(WorkCenterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        Result<WorkCenterDto> result = await _service.GetByIdAsync(id, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Updates an existing work center (code is immutable).</summary>
    [HttpPut("{id:int}")]
    [RequirePermission("work-centers:update")]
    [ProducesResponseType(typeof(WorkCenterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAsync(int id, [FromBody] UpdateWorkCenterRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<WorkCenterDto> result = await _service.UpdateAsync(id, request, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Deactivates the work center (soft delete via IsActive = false).</summary>
    [HttpPost("{id:int}/deactivate")]
    [RequirePermission("work-centers:update")]
    [ProducesResponseType(typeof(WorkCenterDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeactivateAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<WorkCenterDto> result = await _service.DeactivateAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Hard-deletes a work center (blocked when referenced).</summary>
    [HttpDelete("{id:int}")]
    [RequirePermission("work-centers:delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result result = await _service.DeleteAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }
}
