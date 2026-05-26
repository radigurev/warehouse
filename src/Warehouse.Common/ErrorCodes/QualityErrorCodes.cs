namespace Warehouse.Common.ErrorCodes;

/// <summary>
/// Error codes for the Quality domain (quality tests, inspection orders, test executions, quality holds).
/// All codes per SDD-QUAL-001 §4.
/// </summary>
public static class QualityErrorCodes
{
    // ===== Quality Test =====

    /// <summary>Quality test not found.</summary>
    public const string QtNotFound = "QT_NOT_FOUND";

    /// <summary>Quality test is not editable in its current status (must be Draft).</summary>
    public const string QtNotEditable = "QT_NOT_EDITABLE";

    /// <summary>The requested quality-test field cannot be changed after creation.</summary>
    public const string QtFieldNotEditable = "QT_FIELD_NOT_EDITABLE";

    /// <summary>Invalid quality test status transition.</summary>
    public const string InvalidQtStatusTransition = "INVALID_QT_STATUS_TRANSITION";

    /// <summary>Cannot reference a retired quality test on a new inspection line.</summary>
    public const string QtRetired = "QT_RETIRED";

    /// <summary>A quality test with this code and version already exists.</summary>
    public const string DuplicateQtCodeVersion = "DUPLICATE_QT_CODE_VERSION";

    /// <summary>Acceptance criteria are invalid for the test's measurement kind.</summary>
    public const string InvalidAcceptanceCriteria = "INVALID_ACCEPTANCE_CRITERIA";

    /// <summary>Measurement kind must be Numeric, Boolean, or Visual.</summary>
    public const string InvalidMeasurementKind = "INVALID_MEASUREMENT_KIND";

    /// <summary>Invalid quality test code (length, format, or characters).</summary>
    public const string InvalidQtCode = "INVALID_QT_CODE";

    /// <summary>Invalid quality test name (length or empty).</summary>
    public const string InvalidQtName = "INVALID_QT_NAME";

    /// <summary>Invalid quality test description.</summary>
    public const string InvalidQtDescription = "INVALID_QT_DESCRIPTION";

    /// <summary>Invalid unit of measure (length).</summary>
    public const string InvalidUom = "INVALID_UOM";

    // ===== Inspection Order =====

    /// <summary>Inspection order not found.</summary>
    public const string InspectionOrderNotFound = "INSPECTION_ORDER_NOT_FOUND";

    /// <summary>Inspection line not found on this order.</summary>
    public const string InspectionLineNotFound = "INSPECTION_LINE_NOT_FOUND";

    /// <summary>Inspection order is not editable in its current status (must be Draft).</summary>
    public const string InspectionOrderNotEditable = "INSPECTION_ORDER_NOT_EDITABLE";

    /// <summary>Invalid inspection order status transition.</summary>
    public const string InvalidInspectionStatusTransition = "INVALID_INSPECTION_STATUS_TRANSITION";

    /// <summary>Inspection order must have at least one line before it can be started.</summary>
    public const string InspectionOrderRequiresLines = "INSPECTION_ORDER_REQUIRES_LINES";

    /// <summary>Every inspection line must have at least one test execution before completion.</summary>
    public const string InspectionLineMissingExecution = "INSPECTION_LINE_MISSING_EXECUTION";

    /// <summary>An inspection line with this quality test, product, and batch already exists.</summary>
    public const string DuplicateInspectionLine = "DUPLICATE_INSPECTION_LINE";

    /// <summary>Trigger source must be Manual, GoodsReceipt, or ProductionOutput.</summary>
    public const string InvalidTriggerSource = "INVALID_TRIGGER_SOURCE";

    /// <summary>Source reference type and ID are required when trigger source is not Manual.</summary>
    public const string InvalidSourceReference = "INVALID_SOURCE_REFERENCE";

    /// <summary>Source event ID must be 100 characters or fewer.</summary>
    public const string InvalidSourceEventId = "INVALID_SOURCE_EVENT_ID";

    /// <summary>Duplicate inspection order number (internal, should not occur).</summary>
    public const string DuplicateInspectionOrderNumber = "DUPLICATE_INSPECTION_ORDER_NUMBER";

    /// <summary>Notes field length validation failed.</summary>
    public const string InvalidNotes = "INVALID_NOTES";

    /// <summary>Inspection line notes field length validation failed.</summary>
    public const string InvalidLineNotes = "INVALID_LINE_NOTES";

    // ===== Test Execution =====

    /// <summary>The provided value does not match the test's measurement kind.</summary>
    public const string ExecutionKindMismatch = "EXECUTION_KIND_MISMATCH";

    /// <summary>Inconclusive outcome is only permitted for Visual tests.</summary>
    public const string InconclusiveNotAllowedForKind = "INCONCLUSIVE_NOT_ALLOWED_FOR_KIND";

    /// <summary>Notes are required when recording an Inconclusive outcome.</summary>
    public const string InconclusiveRequiresNotes = "INCONCLUSIVE_REQUIRES_NOTES";

    // ===== Quality Hold =====

    /// <summary>Quality hold not found.</summary>
    public const string HoldNotFound = "HOLD_NOT_FOUND";

    /// <summary>An active hold already exists for this product, batch, warehouse, and location.</summary>
    public const string DuplicateActiveHold = "DUPLICATE_ACTIVE_HOLD";

    /// <summary>Invalid hold status transition.</summary>
    public const string InvalidHoldStatusTransition = "INVALID_HOLD_STATUS_TRANSITION";

    /// <summary>Hold reason must be 1–200 characters.</summary>
    public const string InvalidHoldReason = "INVALID_HOLD_REASON";

    /// <summary>Release reason must be 500 characters or fewer.</summary>
    public const string InvalidReleaseReason = "INVALID_RELEASE_REASON";

    // ===== Cross-service / shared =====

    /// <summary>The specified product does not exist or is inactive.</summary>
    public const string InvalidInputProduct = "INVALID_INPUT_PRODUCT";

    /// <summary>The specified batch does not exist or does not belong to the supplied product.</summary>
    public const string InvalidBatch = "INVALID_BATCH";

    /// <summary>A batch ID is required for products with batch tracking enabled.</summary>
    public const string BatchRequired = "BATCH_REQUIRED";

    /// <summary>The specified warehouse does not exist or is inactive.</summary>
    public const string InvalidWarehouse = "INVALID_WAREHOUSE";

    /// <summary>The specified product reference is invalid (e.g., non-positive ID on the active-check query). Per CHG-FEAT-009 V2.</summary>
    public const string InvalidProduct = "INVALID_PRODUCT";

    /// <summary>The specified location does not exist or does not belong to the warehouse.</summary>
    public const string InvalidLocation = "INVALID_LOCATION";

    /// <summary>Quantity must be greater than or equal to 0.</summary>
    public const string InvalidQuantity = "INVALID_QUANTITY";

    // ===== Per-Product Quality Test Requirement (CHG-FEAT-010) =====

    /// <summary>
    /// The supplied quality test is not in <c>Active</c> status and cannot be linked
    /// as a product requirement (only Active tests may be required). Per CHG-FEAT-010 B4/B29/B30.
    /// </summary>
    public const string QtNotActiveForRequirement = "QT_NOT_ACTIVE_FOR_REQUIREMENT";

    /// <summary>
    /// A requirement linking the supplied product and quality test already exists with
    /// <c>IsActive = true</c>; operators MUST unlink first to change the scope.
    /// Per CHG-FEAT-010 B6.
    /// </summary>
    public const string DuplicateProductTestRequirement = "DUPLICATE_PRODUCT_TEST_REQUIREMENT";

    /// <summary>
    /// No active requirement was found for the supplied (product, quality test) pair on
    /// an unlink request. Per CHG-FEAT-010 B11/B35.
    /// </summary>
    public const string ProductTestRequirementNotFound = "PRODUCT_TEST_REQUIREMENT_NOT_FOUND";

    /// <summary>
    /// The supplied <c>requiredOn</c> scope is not one of the permitted values
    /// (<c>GoodsReceipt</c>, <c>ProductionOutput</c>, <c>Both</c>). Per CHG-FEAT-010 V3/V10.
    /// </summary>
    public const string InvalidQtRequirementScope = "INVALID_QT_REQUIREMENT_SCOPE";
}
