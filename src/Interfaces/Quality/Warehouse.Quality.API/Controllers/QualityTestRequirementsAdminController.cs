using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Warehouse.Common.Models;
using Warehouse.Auth.AspNetCore.Authorization;
using Warehouse.Infrastructure.Controllers;
using Warehouse.Quality.API.Interfaces;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Controllers;

/// <summary>
/// Admin-only endpoints for one-time bulk operations on the per-product quality-test
/// requirement table (CHG-FEAT-010 §1 Migration Plan). Operators run the bulk endpoint
/// once after deployment to backfill the requirement table when migrating from the
/// pre-CHG-FEAT-010 "all-Active tests" default.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/quality-test-requirements")]
[Authorize]
public sealed class QualityTestRequirementsAdminController : BaseApiController
{
    private readonly IProductQualityTestRequirementService _service;

    /// <summary>Initializes a new instance with the specified service.</summary>
    public QualityTestRequirementsAdminController(IProductQualityTestRequirementService service)
    {
        _service = service;
    }

    /// <summary>
    /// Bulk-inserts the Cartesian product of the supplied products and quality tests as
    /// active requirement rows. Idempotent — pre-existing active pairs are skipped.
    /// Returns 200 with an object body containing the number of rows inserted.
    /// </summary>
    [HttpPost("bulk")]
    [RequirePermission("quality-tests:update")]
    [ProducesResponseType(typeof(BulkLinkResultBody), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> BulkLinkAsync(
        [FromBody] BulkLinkProductQualityTestsRequest request,
        CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<int> result = await _service.BulkLinkAsync(request, userId, cancellationToken);
        if (!result.IsSuccess)
            return ToProblemResult(result.ErrorCode!, result.ErrorMessage!, result.StatusCode!.Value, result.Extensions);
        return Ok(new BulkLinkResultBody { Inserted = result.Value });
    }

    /// <summary>
    /// Response body for the bulk-link endpoint.
    /// </summary>
    public sealed record BulkLinkResultBody
    {
        /// <summary>Gets the number of new requirement rows persisted.</summary>
        public required int Inserted { get; init; }
    }
}
