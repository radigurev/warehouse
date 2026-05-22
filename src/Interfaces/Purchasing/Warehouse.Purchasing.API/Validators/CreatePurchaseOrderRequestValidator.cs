using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Validators;

/// <summary>
/// Validates the create purchase order request payload per SDD-PURCH-001 section 3.6-3.7.
/// </summary>
public sealed class CreatePurchaseOrderRequestValidator : AbstractValidator<CreatePurchaseOrderRequest>
{
    /// <summary>
    /// Initializes validation rules for purchase order creation.
    /// </summary>
    public CreatePurchaseOrderRequestValidator()
    {
        RuleFor(x => x.SupplierId)
            .GreaterThan(0).WithErrorCode(PurchasingErrorCodes.InvalidSupplier).WithMessage("Supplier ID is required.");

        RuleFor(x => x.DestinationWarehouseId)
            .GreaterThan(0).WithErrorCode(PurchasingErrorCodes.InvalidWarehouse).WithMessage("Destination warehouse ID is required.");

        RuleFor(x => x.ExpectedDeliveryDate)
            .Must(d => d >= DateOnly.FromDateTime(DateTime.UtcNow.Date))
            .WithErrorCode(PurchasingErrorCodes.InvalidDeliveryDate).WithMessage("Expected delivery date must be today or a future date.")
            .When(x => x.ExpectedDeliveryDate.HasValue);

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithErrorCode(PurchasingErrorCodes.InvalidNotes).WithMessage("Notes must not exceed 2000 characters.")
            .When(x => !string.IsNullOrEmpty(x.Notes));

        RuleFor(x => x.Lines)
            .NotEmpty().WithErrorCode(PurchasingErrorCodes.PoMustHaveLines).WithMessage("Purchase order must have at least one line.");

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ProductId)
                .GreaterThan(0).WithErrorCode(PurchasingErrorCodes.InvalidProduct).WithMessage("Product ID is required.");

            line.RuleFor(l => l.OrderedQuantity)
                .GreaterThan(0).WithErrorCode(PurchasingErrorCodes.InvalidQuantity).WithMessage("Ordered quantity must be greater than 0.");

            line.RuleFor(l => l.UnitPrice)
                .GreaterThanOrEqualTo(0).WithErrorCode(PurchasingErrorCodes.InvalidUnitPrice).WithMessage("Unit price must be 0 or greater.");

            line.RuleFor(l => l.Notes)
                .MaximumLength(500).WithErrorCode(PurchasingErrorCodes.InvalidLineNotes).WithMessage("Line notes must not exceed 500 characters.")
                .When(l => !string.IsNullOrEmpty(l.Notes));
        });
    }
}
