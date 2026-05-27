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
/// Read-only access to the quality audit event log (SDD-QUAL-001 §2.5).
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/quality-events")]
[Authorize]
public sealed class QualityEventsController : BaseApiController
{
    private readonly IQualityEventService _service;

    /// <summary>Initializes a new instance with the specified service.</summary>
    public QualityEventsController(IQualityEventService service)
    {
        _service = service;
    }

    /// <summary>Searches quality events with filters and pagination.</summary>
    [HttpGet]
    [RequirePermission("quality-events:read")]
    [ProducesResponseType(typeof(PaginatedResponse<QualityEventDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchAsync([FromQuery] SearchQualityEventsRequest request, CancellationToken cancellationToken)
    {
        Result<PaginatedResponse<QualityEventDto>> result = await _service.SearchAsync(request, cancellationToken);
        return ToActionResult(result);
    }
}
