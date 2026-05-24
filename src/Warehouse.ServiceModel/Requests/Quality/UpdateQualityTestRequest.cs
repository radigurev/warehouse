namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for updating an existing quality test (Draft only).
/// </summary>
public sealed record UpdateQualityTestRequest
{
    /// <summary>Gets the updated test name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the optional updated description.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the optional updated unit of measure.</summary>
    public string? UnitOfMeasure { get; init; }

    /// <summary>Gets the optional updated JSON acceptance-criteria payload.</summary>
    public string? AcceptanceCriteriaJson { get; init; }
}
