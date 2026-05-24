using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Interfaces;

/// <summary>
/// Defines immutable test execution recording and lookup (SDD-QUAL-001 §2.3).
/// </summary>
public interface ITestExecutionService
{
    /// <summary>Records an immutable test execution against an inspection line.</summary>
    Task<Result<TestExecutionDto>> RecordAsync(int orderId, int lineId, RecordTestExecutionRequest request, int userId, CancellationToken cancellationToken);

    /// <summary>Lists executions for an inspection line ordered by ExecutedAtUtc ascending.</summary>
    Task<Result<IReadOnlyList<TestExecutionDto>>> ListForLineAsync(int orderId, int lineId, CancellationToken cancellationToken);
}
