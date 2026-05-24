using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Interfaces;

/// <summary>
/// Defines quality hold place / release / search operations (SDD-QUAL-001 §2.4).
/// </summary>
public interface IQualityHoldService
{
    /// <summary>Places a new quality hold.</summary>
    Task<Result<QualityHoldDto>> PlaceAsync(PlaceQualityHoldRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Releases an active hold.</summary>
    Task<Result<QualityHoldDto>> ReleaseAsync(int id, ReleaseQualityHoldRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Gets a hold by ID.</summary>
    Task<Result<QualityHoldDto>> GetByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>Searches holds with filters and pagination.</summary>
    Task<Result<PaginatedResponse<QualityHoldDto>>> SearchAsync(SearchQualityHoldsRequest request, CancellationToken cancellationToken);
}
