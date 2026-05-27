using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Auth.AspNetCore.Authorization;
using Warehouse.Infrastructure.Controllers;
using Warehouse.Quality.API.Interfaces;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;
using Warehouse.ServiceModel.Responses.Quality;

namespace Warehouse.Quality.API.Controllers;

/// <summary>
/// Handles quality hold place/release/search operations (SDD-QUAL-001 §2.4).
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/quality-holds")]
[Authorize]
public sealed class QualityHoldsController : BaseApiController
{
    private readonly IQualityHoldService _service;

    /// <summary>Initializes a new instance with the specified service.</summary>
    public QualityHoldsController(IQualityHoldService service)
    {
        _service = service;
    }

    /// <summary>Places a new quality hold.</summary>
    [HttpPost]
    [RequirePermission("quality-holds:create")]
    [ProducesResponseType(typeof(QualityHoldDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> PlaceAsync([FromBody] PlaceQualityHoldRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<QualityHoldDto> result = await _service.PlaceAsync(request, userId, cancellationToken);
        return ToCreatedResult(result, "GetQualityHoldById", dto => new { id = dto.Id });
    }

    /// <summary>Lists/searches quality holds.</summary>
    [HttpGet]
    [RequirePermission("quality-holds:read")]
    [ProducesResponseType(typeof(PaginatedResponse<QualityHoldDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchAsync([FromQuery] SearchQualityHoldsRequest request, CancellationToken cancellationToken)
    {
        Result<PaginatedResponse<QualityHoldDto>> result = await _service.SearchAsync(request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Gets a quality hold by ID.</summary>
    [HttpGet("{id:int}", Name = "GetQualityHoldById")]
    [RequirePermission("quality-holds:read")]
    [ProducesResponseType(typeof(QualityHoldDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        Result<QualityHoldDto> result = await _service.GetByIdAsync(id, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Returns whether the supplied (warehouseId, productId) pair has any active quality holds.
    /// Used by the Fulfillment pick-list generation gate per CHG-FEAT-009 §2.1.
    /// </summary>
    [HttpGet("active-check")]
    [RequirePermission("quality-holds:read")]
    [ProducesResponseType(typeof(ActiveHoldsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetActiveCheckAsync([FromQuery] int warehouseId, [FromQuery] int productId, CancellationToken cancellationToken)
    {
        if (warehouseId <= 0)
            return ToProblemResult(QualityErrorCodes.InvalidWarehouse, "Warehouse ID must be a positive integer.", StatusCodes.Status400BadRequest);

        if (productId <= 0)
            return ToProblemResult(QualityErrorCodes.InvalidProduct, "Product ID must be a positive integer.", StatusCodes.Status400BadRequest);

        Result<ActiveHoldsResponse> result = await _service.GetActiveHoldsAsync(warehouseId, productId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Releases an active quality hold.</summary>
    [HttpPost("{id:int}/release")]
    [RequirePermission("quality-holds:release")]
    [ProducesResponseType(typeof(QualityHoldDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReleaseAsync(int id, [FromBody] ReleaseQualityHoldRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<QualityHoldDto> result = await _service.ReleaseAsync(id, request, userId, cancellationToken);
        return ToActionResult(result);
    }
}
