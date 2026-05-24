using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Interfaces;

/// <summary>
/// Defines quality test definition CRUD and status-transition operations (SDD-QUAL-001 §2.1).
/// </summary>
public interface IQualityTestService
{
    /// <summary>Creates a new QualityTest in Draft status.</summary>
    Task<Result<QualityTestDto>> CreateAsync(CreateQualityTestRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Gets a quality test by ID.</summary>
    Task<Result<QualityTestDto>> GetByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>Searches quality tests with filters and pagination.</summary>
    Task<Result<PaginatedResponse<QualityTestDto>>> SearchAsync(SearchQualityTestsRequest request, CancellationToken cancellationToken);

    /// <summary>Updates a Draft quality test.</summary>
    Task<Result<QualityTestDto>> UpdateAsync(int id, UpdateQualityTestRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Transitions Draft -> Active.</summary>
    Task<Result<QualityTestDto>> ActivateAsync(int id, int userId, CancellationToken cancellationToken);

    /// <summary>Transitions Active/Draft -> Retired.</summary>
    Task<Result<QualityTestDto>> RetireAsync(int id, int userId, CancellationToken cancellationToken);

    /// <summary>Spawns a new Draft version of the test.</summary>
    Task<Result<QualityTestDto>> CreateNewVersionAsync(int id, int userId, CancellationToken cancellationToken);

    /// <summary>Hard-deletes a Draft, unreferenced quality test.</summary>
    Task<Result> DeleteAsync(int id, int userId, CancellationToken cancellationToken);
}
