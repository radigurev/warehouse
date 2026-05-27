using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Warehouse.Common.Models;
using Warehouse.Auth.AspNetCore.Authorization;
using Warehouse.Infrastructure.Controllers;
using Warehouse.Quality.API.Interfaces;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Controllers;

/// <summary>
/// Handles per-product quality-test requirement endpoints
/// (<c>/api/v1/products/{productId}/quality-tests</c>) per CHG-FEAT-010.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/products/{productId:int}/quality-tests")]
[Authorize]
public sealed class ProductQualityTestsController : BaseApiController
{
    private readonly IProductQualityTestRequirementService _service;

    /// <summary>Initializes a new instance with the specified service.</summary>
    public ProductQualityTestsController(IProductQualityTestRequirementService service)
    {
        _service = service;
    }

    /// <summary>
    /// Links a quality test to the product (or re-activates a previously soft-deleted
    /// row in place). Returns 201 for a fresh link or 200 for re-activation.
    /// </summary>
    [HttpPost]
    [RequirePermission("quality-tests:update")]
    [ProducesResponseType(typeof(ProductQualityTestRequirementDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProductQualityTestRequirementDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> LinkAsync(
        int productId,
        [FromBody] LinkProductQualityTestRequest request,
        CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<ProductQualityTestRequirementDto> result =
            await _service.LinkAsync(productId, request, userId, cancellationToken);
        return MapLinkResult(result);
    }

    /// <summary>
    /// Unlinks (soft-deletes) the active requirement for the supplied (product, quality
    /// test) pair. Returns 404 when no active row exists.
    /// </summary>
    [HttpDelete("{qualityTestId:int}")]
    [RequirePermission("quality-tests:update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnlinkAsync(
        int productId,
        int qualityTestId,
        CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result result = await _service.UnlinkAsync(productId, qualityTestId, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Lists all requirement rows for the product. Returns 200 with an empty list when
    /// no rows match (read-tolerant per CHG-FEAT-010 B21).
    /// </summary>
    [HttpGet]
    [RequirePermission("quality-tests:read")]
    [ProducesResponseType(typeof(IReadOnlyList<ProductQualityTestRequirementDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListAsync(
        int productId,
        [FromQuery] bool includeInactive = false,
        [FromQuery] string? requiredOn = null,
        CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<ProductQualityTestRequirementDto>> result =
            await _service.ListAsync(productId, includeInactive, requiredOn, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Routes a link result to either 201 (fresh insert), 200 (re-activation), or the
    /// matching ProblemDetails failure code.
    /// </summary>
    private IActionResult MapLinkResult(Result<ProductQualityTestRequirementDto> result)
    {
        if (!result.IsSuccess)
            return ToProblemResult(result.ErrorCode!, result.ErrorMessage!, result.StatusCode!.Value, result.Extensions);

        if (result.StatusCode == StatusCodes.Status200OK)
            return Ok(result.Value);

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }
}
