using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Warehouse.Common.Models;
using Warehouse.Auth.AspNetCore.Authorization;
using Warehouse.Infrastructure.Controllers;
using Warehouse.Production.API.Interfaces;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;

namespace Warehouse.Production.API.Controllers;

/// <summary>
/// Handles material-consumption recording and querying for production orders.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/production-orders/{moId:int}/consumption")]
[Authorize]
public sealed class MaterialConsumptionsController : BaseApiController
{
    private readonly IMaterialConsumptionService _service;

    /// <summary>Initializes a new instance with the specified service.</summary>
    public MaterialConsumptionsController(IMaterialConsumptionService service)
    {
        _service = service;
    }

    /// <summary>Records material consumption against a production order.</summary>
    [HttpPost]
    [RequirePermission("production-consumption:create")]
    [ProducesResponseType(typeof(MaterialConsumptionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RecordAsync(int moId, [FromBody] RecordMaterialConsumptionRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<MaterialConsumptionDto> result = await _service.RecordAsync(moId, request, userId, cancellationToken);
        return ToCreatedResult(result, "GetProductionOrderById", _ => new { id = moId });
    }

    /// <summary>Lists material-consumption records for the production order.</summary>
    [HttpGet]
    [RequirePermission("production-consumption:read")]
    [ProducesResponseType(typeof(IReadOnlyList<MaterialConsumptionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListAsync(int moId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<MaterialConsumptionDto>> result = await _service.ListForOrderAsync(moId, cancellationToken);
        return ToActionResult(result);
    }
}
