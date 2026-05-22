using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Interfaces;

/// <summary>
/// Defines work-center CRUD operations.
/// </summary>
public interface IWorkCenterService
{
    /// <summary>Creates a new work center.</summary>
    Task<Result<WorkCenterDto>> CreateAsync(CreateWorkCenterRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Gets a work center by ID.</summary>
    Task<Result<WorkCenterDto>> GetByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>Searches work centers with filters and pagination.</summary>
    Task<Result<PaginatedResponse<WorkCenterDto>>> SearchAsync(SearchWorkCentersRequest request, CancellationToken cancellationToken);

    /// <summary>Updates an existing work center (code is immutable).</summary>
    Task<Result<WorkCenterDto>> UpdateAsync(int id, UpdateWorkCenterRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Deactivates a work center (IsActive = false).</summary>
    Task<Result<WorkCenterDto>> DeactivateAsync(int id, int userId, CancellationToken cancellationToken);

    /// <summary>Hard-deletes a work center (only when unreferenced).</summary>
    Task<Result> DeleteAsync(int id, int userId, CancellationToken cancellationToken);
}
