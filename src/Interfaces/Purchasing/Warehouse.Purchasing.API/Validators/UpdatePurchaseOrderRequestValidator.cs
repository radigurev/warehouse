using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Validators;

/// <summary>
/// Validates the update purchase order header request payload per SDD-PURCH-001 section 3.6-3.7.
/// Mirrors the header-level rules from <see cref="CreatePurchaseOrderRequestValidator"/>; lines are
/// updated via the dedicated PO-line endpoints and validated separately.
/// </summary>
public sealed class UpdatePurchaseOrderRequestValidator : AbstractValidator<UpdatePurchaseOrderRequest>
{
    /// <summary>
    /// Initializes validation rules for purchase order header update.
    /// </summary>
    public UpdatePurchaseOrderRequestValidator()
    {
        RuleFor(x => x.DestinationWarehouseId)
            .GreaterThan(0).WithErrorCode(PurchasingErrorCodes.InvalidWarehouse).WithMessage("Destination warehouse ID is required.");

        RuleFor(x => x.ExpectedDeliveryDate)
            .Must(d => d >= DateOnly.FromDateTime(DateTime.UtcNow.Date))
            .WithErrorCode(PurchasingErrorCodes.InvalidDeliveryDate).WithMessage("Expected delivery date must be today or a future date.")
            .When(x => x.ExpectedDeliveryDate.HasValue);

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithErrorCode(PurchasingErrorCodes.InvalidNotes).WithMessage("Notes must not exceed 2000 characters.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}
