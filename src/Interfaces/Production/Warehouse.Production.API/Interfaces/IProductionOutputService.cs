using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;

namespace Warehouse.Production.API.Interfaces;

/// <summary>
/// Defines production output (finished-goods) recording and querying operations.
/// </summary>
public interface IProductionOutputService
{
    /// <summary>Records finished-goods output against a production order and publishes <c>ProductionOutputEvent</c>.</summary>
    Task<Result<ProductionOutputDto>> RecordAsync(int moId, RecordProductionOutputRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Lists output records for a production order.</summary>
    Task<Result<IReadOnlyList<ProductionOutputDto>>> ListForOrderAsync(int moId, CancellationToken cancellationToken);
}
