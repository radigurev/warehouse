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
/// Handles quality test definition CRUD and status-transition operations (SDD-QUAL-001).
/// </summary>
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/quality-tests")]
[Authorize]
public sealed class QualityTestsController : BaseApiController
{
    private readonly IQualityTestService _service;

    /// <summary>Initializes a new instance with the specified service.</summary>
    public QualityTestsController(IQualityTestService service)
    {
        _service = service;
    }

    /// <summary>Creates a new quality test (Draft).</summary>
    [HttpPost]
    [RequirePermission("quality-tests:create")]
    [ProducesResponseType(typeof(QualityTestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAsync([FromBody] CreateQualityTestRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<QualityTestDto> result = await _service.CreateAsync(request, userId, cancellationToken);
        return ToCreatedResult(result, "GetQualityTestById", dto => new { id = dto.Id });
    }

    /// <summary>Lists/searches quality tests.</summary>
    [HttpGet]
    [RequirePermission("quality-tests:read")]
    [ProducesResponseType(typeof(PaginatedResponse<QualityTestDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SearchAsync([FromQuery] SearchQualityTestsRequest request, CancellationToken cancellationToken)
    {
        Result<PaginatedResponse<QualityTestDto>> result = await _service.SearchAsync(request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Gets a quality test by ID.</summary>
    [HttpGet("{id:int}", Name = "GetQualityTestById")]
    [RequirePermission("quality-tests:read")]
    [ProducesResponseType(typeof(QualityTestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        Result<QualityTestDto> result = await _service.GetByIdAsync(id, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Updates a Draft quality test.</summary>
    [HttpPut("{id:int}")]
    [RequirePermission("quality-tests:update")]
    [ProducesResponseType(typeof(QualityTestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateAsync(int id, [FromBody] UpdateQualityTestRequest request, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<QualityTestDto> result = await _service.UpdateAsync(id, request, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Transitions Draft -> Active.</summary>
    [HttpPost("{id:int}/activate")]
    [RequirePermission("quality-tests:update")]
    [ProducesResponseType(typeof(QualityTestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ActivateAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<QualityTestDto> result = await _service.ActivateAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Transitions Active/Draft -> Retired.</summary>
    [HttpPost("{id:int}/retire")]
    [RequirePermission("quality-tests:update")]
    [ProducesResponseType(typeof(QualityTestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RetireAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<QualityTestDto> result = await _service.RetireAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Spawns a new Draft version of the test.</summary>
    [HttpPost("{id:int}/new-version")]
    [RequirePermission("quality-tests:create")]
    [ProducesResponseType(typeof(QualityTestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateNewVersionAsync(int id, CancellationToken cancellationToken)
    {
        int userId = GetCurrentUserId();
        Result<QualityTestDto> result = await _service.CreateNewVersionAsync(id, userId, cancellationToken);
        return ToCreatedResult(result, "GetQualityTestById", dto => new { id = dto.Id });
    }

    /// <summary>Hard-deletes a Draft, unreferenced test.</summary>
    [HttpDelete("{id:int}")]
    [RequirePermission("quality-tests:delete")]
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
