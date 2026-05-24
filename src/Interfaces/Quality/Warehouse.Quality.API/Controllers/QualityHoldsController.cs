using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Authorization;
using Warehouse.Infrastructure.Controllers;
using Warehouse.Quality.API.Interfaces;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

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
