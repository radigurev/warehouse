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
/// Handles finished-goods output recording and querying for production orders.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/production-orders/{moId:int}/output")]
[Authorize]
public sealed class ProductionOutputsController : BaseApiController
{
    private readonly IProductionOutputService _service;

    /// <summary>Initializes a new instance with the specified service.</summary>
    public ProductionOutputsController(IProductionOutputService service)
    {
        _service = service;
    }

    /// <summary>Records finished-goods output against a production order.</summary>
    [HttpPost]
    [RequirePermission("production-output:create")]
    [ProducesResponseType(typeof(ProductionOutputDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RecordAsync(int moId, [FromBody] RecordProductionOutputRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<ProductionOutputDto> result = await _service.RecordAsync(moId, request, userId, cancellationToken);
        return ToCreatedResult(result, "GetProductionOrderById", _ => new { id = moId });
    }

    /// <summary>Lists production output records for the production order.</summary>
    [HttpGet]
    [RequirePermission("production-output:read")]
    [ProducesResponseType(typeof(IReadOnlyList<ProductionOutputDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListAsync(int moId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ProductionOutputDto>> result = await _service.ListForOrderAsync(moId, cancellationToken);
        return ToActionResult(result);
    }
}
