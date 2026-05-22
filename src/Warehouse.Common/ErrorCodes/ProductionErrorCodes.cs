namespace Warehouse.Common.ErrorCodes;

/// <summary>
/// Error codes for the Production domain (production orders, work centers, material consumption, output).
/// </summary>
public static class ProductionErrorCodes
{
    /// <summary>Production order not found.</summary>
    public const string MoNotFound = "MO_NOT_FOUND";

    /// <summary>Production order is not editable in its current status.</summary>
    public const string MoNotEditable = "MO_NOT_EDITABLE";

    /// <summary>Invalid MO status transition.</summary>
    public const string InvalidMoStatusTransition = "INVALID_MO_STATUS_TRANSITION";

    /// <summary>MO must have at least one Input line before release.</summary>
    public const string MoMustHaveInputLines = "MO_MUST_HAVE_INPUT_LINES";

    /// <summary>MO must have exactly one Output line.</summary>
    public const string MoMustHaveOutputLines = "MO_MUST_HAVE_OUTPUT_LINES";

    /// <summary>Duplicate MO number (internal — should not occur in normal operation).</summary>
    public const string DuplicateMoNumber = "DUPLICATE_MO_NUMBER";

    /// <summary>Duplicate MO line for same (LineKind, ProductId).</summary>
    public const string DuplicateMoLine = "DUPLICATE_MO_LINE";

    /// <summary>Invalid line kind (must be Input or Output).</summary>
    public const string InvalidLineKind = "INVALID_LINE_KIND";

    /// <summary>Work center not found.</summary>
    public const string WorkCenterNotFound = "WORK_CENTER_NOT_FOUND";

    /// <summary>Duplicate work-center code.</summary>
    public const string DuplicateWorkCenterCode = "DUPLICATE_WORK_CENTER_CODE";

    /// <summary>Work center is referenced by one or more production orders.</summary>
    public const string WorkCenterInUse = "WORK_CENTER_IN_USE";

    /// <summary>Invalid work-center code (length or characters).</summary>
    public const string InvalidWorkCenterCode = "INVALID_WORK_CENTER_CODE";

    /// <summary>Invalid work-center name (length or empty).</summary>
    public const string InvalidWorkCenterName = "INVALID_WORK_CENTER_NAME";

    /// <summary>Invalid capacity-per-hour value (must be greater than or equal to 0).</summary>
    public const string InvalidCapacity = "INVALID_CAPACITY";

    /// <summary>Invalid date (e.g., end date before start date, or start date in the past).</summary>
    public const string InvalidDate = "INVALID_DATE";

    /// <summary>BOM does not match the production order's parent product.</summary>
    public const string InvalidBom = "INVALID_BOM";

    /// <summary>BOM not found (cross-service 404 from Inventory).</summary>
    public const string BomNotFound = "BOM_NOT_FOUND";

    /// <summary>Invalid input product or line reference for the production order.</summary>
    public const string InvalidInputProduct = "INVALID_INPUT_PRODUCT";

    /// <summary>Invalid output product or line reference for the production order.</summary>
    public const string InvalidOutputProduct = "INVALID_OUTPUT_PRODUCT";

    /// <summary>Insufficient input stock available for consumption.</summary>
    public const string InsufficientInputStock = "INSUFFICIENT_INPUT_STOCK";

    /// <summary>Batch ID required for the specified product (batch tracking enabled).</summary>
    public const string BatchRequired = "BATCH_REQUIRED";
}
