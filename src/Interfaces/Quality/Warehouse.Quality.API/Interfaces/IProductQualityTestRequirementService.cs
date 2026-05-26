using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Interfaces;

/// <summary>
/// Defines link / unlink / list operations for per-product quality-test requirements
/// (CHG-FEAT-010, SDD-QUAL-001 §2.2.4).
/// </summary>
public interface IProductQualityTestRequirementService
{
    /// <summary>
    /// Links the supplied quality test to the supplied product (or re-activates a
    /// previously soft-deleted row in place). Returns the persisted DTO and a status
    /// code of 201 for fresh inserts or 200 for re-activations.
    /// </summary>
    Task<Result<ProductQualityTestRequirementDto>> LinkAsync(
        int productId,
        LinkProductQualityTestRequest request,
        int userId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Soft-deletes the active requirement for the supplied (product, quality test)
    /// pair by setting <c>IsActive = false</c> and stamping the deactivation audit
    /// columns. Returns 404 when no active row exists.
    /// </summary>
    Task<Result> UnlinkAsync(
        int productId,
        int qualityTestId,
        int userId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Lists all requirement rows for the supplied product, optionally including
    /// soft-deleted rows and filtering by <c>requiredOn</c> scope. A <c>requiredOn</c>
    /// filter matches rows with the exact scope OR <c>Both</c>.
    /// </summary>
    Task<Result<IReadOnlyList<ProductQualityTestRequirementDto>>> ListAsync(
        int productId,
        bool includeInactive,
        string? requiredOn,
        CancellationToken cancellationToken);

    /// <summary>
    /// Idempotently materialises the Cartesian product of supplied products and quality
    /// tests as active requirement rows. Existing active pairs are skipped; pairs whose
    /// quality test is missing or non-Active are excluded. Returns the count of rows
    /// inserted (excludes skipped duplicates).
    /// </summary>
    Task<Result<int>> BulkLinkAsync(
        BulkLinkProductQualityTestsRequest request,
        int userId,
        CancellationToken cancellationToken);
}
