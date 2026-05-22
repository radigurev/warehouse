using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;

namespace Warehouse.Production.API.Interfaces;

/// <summary>
/// Defines material consumption recording and querying operations.
/// </summary>
public interface IMaterialConsumptionService
{
    /// <summary>Records material consumption against a production order and publishes <c>MaterialConsumedEvent</c>.</summary>
    Task<Result<MaterialConsumptionDto>> RecordAsync(int moId, RecordMaterialConsumptionRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Lists consumption records for a production order.</summary>
    Task<Result<IReadOnlyList<MaterialConsumptionDto>>> ListForOrderAsync(int moId, CancellationToken cancellationToken);
}
