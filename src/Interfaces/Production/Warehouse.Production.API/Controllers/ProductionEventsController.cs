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
/// Exposes the immutable production-event audit log.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/production-events")]
[Authorize]
public sealed class ProductionEventsController : BaseApiController
{
    private readonly IProductionEventService _service;

    /// <summary>Initializes a new instance with the specified service.</summary>
    public ProductionEventsController(IProductionEventService service)
    {
        _service = service;
    }

    /// <summary>Lists production events with filters and pagination.</summary>
    [HttpGet]
    [RequirePermission("production-events:read")]
    [ProducesResponseType(typeof(PaginatedResponse<ProductionEventDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchAsync([FromQuery] SearchProductionEventsRequest request, CancellationToken cancellationToken)
    {
        Result<PaginatedResponse<ProductionEventDto>> result = await _service.SearchAsync(request, cancellationToken);
        return ToActionResult(result);
    }
}
