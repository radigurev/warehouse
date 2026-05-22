using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Validators;

/// <summary>
/// Validates the update purchase order line request payload per SDD-PURCH-001 section 3.6-3.7.
/// Mirrors the per-line rules embedded in <see cref="CreatePurchaseOrderRequestValidator"/>; the
/// product identifier is immutable on update and therefore omitted.
/// </summary>
public sealed class UpdatePurchaseOrderLineRequestValidator : AbstractValidator<UpdatePurchaseOrderLineRequest>
{
    /// <summary>
    /// Initializes validation rules for purchase order line update.
    /// </summary>
    public UpdatePurchaseOrderLineRequestValidator()
    {
        RuleFor(x => x.OrderedQuantity)
            .GreaterThan(0).WithErrorCode(PurchasingErrorCodes.InvalidQuantity).WithMessage("Ordered quantity must be greater than 0.");

        RuleFor(x => x.UnitPrice)
            .GreaterThanOrEqualTo(0).WithErrorCode(PurchasingErrorCodes.InvalidUnitPrice).WithMessage("Unit price must be 0 or greater.");

        RuleFor(x => x.Notes)
            .MaximumLength(500).WithErrorCode(PurchasingErrorCodes.InvalidLineNotes).WithMessage("Line notes must not exceed 500 characters.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}
