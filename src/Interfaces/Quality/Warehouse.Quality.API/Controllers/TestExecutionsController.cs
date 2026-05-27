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
/// Handles immutable test execution recording and lookup nested under an inspection order/line.
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/inspection-orders/{orderId:int}/lines/{lineId:int}/executions")]
[Authorize]
public sealed class TestExecutionsController : BaseApiController
{
    private readonly ITestExecutionService _service;

    /// <summary>Initializes a new instance with the specified service.</summary>
    public TestExecutionsController(ITestExecutionService service)
    {
        _service = service;
    }

    /// <summary>Records a new immutable test execution against the inspection line.</summary>
    [HttpPost]
    [RequirePermission("quality-inspections:update")]
    [ProducesResponseType(typeof(TestExecutionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RecordAsync(int orderId, int lineId, [FromBody] RecordTestExecutionRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<TestExecutionDto> result = await _service.RecordAsync(orderId, lineId, request, userId, cancellationToken);
        return ToCreatedResult(result, "GetInspectionOrderById", _ => new { id = orderId });
    }

    /// <summary>Lists executions for an inspection line ordered by ExecutedAtUtc ascending.</summary>
    [HttpGet]
    [RequirePermission("quality-inspections:read")]
    [ProducesResponseType(typeof(IReadOnlyList<TestExecutionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListAsync(int orderId, int lineId, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<TestExecutionDto>> result = await _service.ListForLineAsync(orderId, lineId, cancellationToken);
        return ToActionResult(result);
    }
}
