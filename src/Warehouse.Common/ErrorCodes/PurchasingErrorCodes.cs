namespace Warehouse.Common.ErrorCodes;

/// <summary>
/// Error codes for the Purchasing domain (suppliers, POs, goods receipts, returns).
/// </summary>
public static class PurchasingErrorCodes
{
    /// <summary>Supplier not found.</summary>
    public const string SupplierNotFound = "SUPPLIER_NOT_FOUND";

    /// <summary>Duplicate supplier code.</summary>
    public const string DuplicateSupplierCode = "DUPLICATE_SUPPLIER_CODE";

    /// <summary>Duplicate supplier email.</summary>
    public const string DuplicateSupplierEmail = "DUPLICATE_SUPPLIER_EMAIL";

    /// <summary>Supplier is inactive.</summary>
    public const string SupplierInactive = "SUPPLIER_INACTIVE";

    /// <summary>Supplier already active.</summary>
    public const string SupplierAlreadyActive = "SUPPLIER_ALREADY_ACTIVE";

    /// <summary>Supplier has open purchase orders.</summary>
    public const string SupplierHasOpenPos = "SUPPLIER_HAS_OPEN_POS";

    /// <summary>Duplicate supplier category name.</summary>
    public const string DuplicateCategoryName = "DUPLICATE_CATEGORY_NAME";

    /// <summary>Purchase order not found.</summary>
    public const string PoNotFound = "PO_NOT_FOUND";

    /// <summary>Purchase order line not found.</summary>
    public const string PoLineNotFound = "PO_LINE_NOT_FOUND";

    /// <summary>Purchase order is not editable in current status.</summary>
    public const string PoNotEditable = "PO_NOT_EDITABLE";

    /// <summary>Invalid PO status transition.</summary>
    public const string InvalidPoStatusTransition = "INVALID_PO_STATUS_TRANSITION";

    /// <summary>Purchase order must have at least one line.</summary>
    public const string PoMustHaveLines = "PO_MUST_HAVE_LINES";

    /// <summary>Duplicate PO line for same product.</summary>
    public const string DuplicatePoLine = "DUPLICATE_PO_LINE";

    /// <summary>PO has receipts and cannot be deleted.</summary>
    public const string PoHasReceipts = "PO_HAS_RECEIPTS";

    /// <summary>PO is already closed.</summary>
    public const string PoAlreadyClosed = "PO_ALREADY_CLOSED";

    /// <summary>PO is not in receivable status.</summary>
    public const string PoNotReceivable = "PO_NOT_RECEIVABLE";

    /// <summary>Goods receipt not found.</summary>
    public const string ReceiptNotFound = "RECEIPT_NOT_FOUND";

    /// <summary>Receipt line not found.</summary>
    public const string ReceiptLineNotFound = "RECEIPT_LINE_NOT_FOUND";

    /// <summary>Goods receipt already completed.</summary>
    public const string ReceiptAlreadyCompleted = "RECEIPT_ALREADY_COMPLETED";

    /// <summary>Received quantity exceeds ordered quantity.</summary>
    public const string OverReceipt = "OVER_RECEIPT";

    /// <summary>PO line has been fully received.</summary>
    public const string LineFullyReceived = "LINE_FULLY_RECEIVED";

    /// <summary>Receipt line already inspected.</summary>
    public const string LineAlreadyInspected = "LINE_ALREADY_INSPECTED";

    /// <summary>Receipt line is not in quarantine status.</summary>
    public const string LineNotQuarantined = "LINE_NOT_QUARANTINED";

    /// <summary>Supplier return not found.</summary>
    public const string ReturnNotFound = "RETURN_NOT_FOUND";

    /// <summary>Return already confirmed.</summary>
    public const string ReturnAlreadyConfirmed = "RETURN_ALREADY_CONFIRMED";

    /// <summary>Return must have at least one line.</summary>
    public const string ReturnMustHaveLines = "RETURN_MUST_HAVE_LINES";

    /// <summary>Invalid return status for this operation.</summary>
    public const string InvalidReturnStatus = "INVALID_RETURN_STATUS";

    /// <summary>Invalid return status transition.</summary>
    public const string InvalidReturnStatusTransition = "INVALID_RETURN_STATUS_TRANSITION";

    /// <summary>Invalid supplier name (missing or exceeds 200 characters).</summary>
    public const string InvalidSupplierName = "INVALID_SUPPLIER_NAME";

    /// <summary>Invalid tax identification number (exceeds 50 characters).</summary>
    public const string InvalidTaxId = "INVALID_TAX_ID";

    /// <summary>Invalid payment term days (outside 0-365 range).</summary>
    public const string InvalidPaymentTerms = "INVALID_PAYMENT_TERMS";

    /// <summary>Invalid notes (exceeds maximum length).</summary>
    public const string InvalidNotes = "INVALID_NOTES";

    /// <summary>Invalid category name (missing or exceeds 100 characters).</summary>
    public const string InvalidCategoryName = "INVALID_CATEGORY_NAME";

    /// <summary>Invalid category description (exceeds 500 characters).</summary>
    public const string InvalidCategoryDescription = "INVALID_CATEGORY_DESCRIPTION";

    /// <summary>Invalid warehouse identifier.</summary>
    public const string InvalidWarehouse = "INVALID_WAREHOUSE";

    /// <summary>Invalid expected delivery date (not today or future).</summary>
    public const string InvalidDeliveryDate = "INVALID_DELIVERY_DATE";

    /// <summary>Invalid quantity (must be greater than 0).</summary>
    public const string InvalidQuantity = "INVALID_QUANTITY";

    /// <summary>Invalid unit price (must be 0 or greater).</summary>
    public const string InvalidUnitPrice = "INVALID_UNIT_PRICE";

    /// <summary>Invalid line notes (exceeds 500 characters).</summary>
    public const string InvalidLineNotes = "INVALID_LINE_NOTES";

    /// <summary>Invalid address type (must be Billing, Shipping, or Both).</summary>
    public const string InvalidAddressType = "INVALID_ADDRESS_TYPE";

    /// <summary>Invalid street line (missing or exceeds 200 characters).</summary>
    public const string InvalidStreet = "INVALID_STREET";

    /// <summary>Invalid city (missing or exceeds 100 characters).</summary>
    public const string InvalidCity = "INVALID_CITY";

    /// <summary>Invalid state or province (exceeds 100 characters).</summary>
    public const string InvalidStateProvince = "INVALID_STATE_PROVINCE";

    /// <summary>Invalid postal code (missing or exceeds 20 characters).</summary>
    public const string InvalidPostalCode = "INVALID_POSTAL_CODE";

    /// <summary>Invalid ISO 3166-1 alpha-2 country code.</summary>
    public const string InvalidCountryCode = "INVALID_COUNTRY_CODE";

    /// <summary>Invalid phone type (must be Mobile, Landline, or Fax).</summary>
    public const string InvalidPhoneType = "INVALID_PHONE_TYPE";

    /// <summary>Invalid phone number (missing, too short, too long, or invalid format).</summary>
    public const string InvalidPhoneNumber = "INVALID_PHONE_NUMBER";

    /// <summary>Invalid phone extension (exceeds 10 characters or contains non-digits).</summary>
    public const string InvalidExtension = "INVALID_EXTENSION";

    /// <summary>Invalid email type (must be General, Billing, or Support).</summary>
    public const string InvalidEmailType = "INVALID_EMAIL_TYPE";

    /// <summary>Invalid email address (missing, malformed, or exceeds 256 characters).</summary>
    public const string InvalidEmail = "INVALID_EMAIL";

    /// <summary>Invalid purchase order identifier (must be greater than 0).</summary>
    public const string InvalidPo = "INVALID_PO";

    /// <summary>Invalid purchase order line identifier (must be greater than 0).</summary>
    public const string InvalidPoLine = "INVALID_PO_LINE";

    /// <summary>Invalid supplier identifier (must be greater than 0).</summary>
    public const string InvalidSupplier = "INVALID_SUPPLIER";

    /// <summary>Invalid supplier code (exceeds length or contains invalid characters).</summary>
    public const string InvalidSupplierCode = "INVALID_SUPPLIER_CODE";

    /// <summary>Invalid product identifier (must be greater than 0).</summary>
    public const string InvalidProduct = "INVALID_PRODUCT";

    /// <summary>Goods receipt must have at least one line.</summary>
    public const string ReceiptMustHaveLines = "RECEIPT_MUST_HAVE_LINES";

    /// <summary>Invalid batch number (exceeds 50 characters).</summary>
    public const string InvalidBatchNumber = "INVALID_BATCH_NUMBER";

    /// <summary>Invalid manufacturing date (in the future).</summary>
    public const string InvalidManufacturingDate = "INVALID_MANUFACTURING_DATE";

    /// <summary>Invalid expiry date (not after manufacturing date).</summary>
    public const string InvalidExpiryDate = "INVALID_EXPIRY_DATE";

    /// <summary>Invalid return reason (missing or exceeds 500 characters).</summary>
    public const string InvalidReturnReason = "INVALID_RETURN_REASON";

    /// <summary>Invalid inspection status (must be Accepted, Rejected, or Quarantined).</summary>
    public const string InvalidInspectionStatus = "INVALID_INSPECTION_STATUS";

    /// <summary>Invalid inspection note (exceeds 2000 characters).</summary>
    public const string InvalidInspectionNote = "INVALID_INSPECTION_NOTE";
}
