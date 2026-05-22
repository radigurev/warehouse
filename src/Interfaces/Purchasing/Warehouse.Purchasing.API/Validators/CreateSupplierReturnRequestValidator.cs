using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Validators;

/// <summary>
/// Validates the create supplier return request payload per SDD-PURCH-001 section 3.11-3.12.
/// </summary>
public sealed class CreateSupplierReturnRequestValidator : AbstractValidator<CreateSupplierReturnRequest>
{
    /// <summary>
    /// Initializes validation rules for supplier return creation.
    /// </summary>
    public CreateSupplierReturnRequestValidator()
    {
        RuleFor(x => x.SupplierId)
            .GreaterThan(0).WithErrorCode(PurchasingErrorCodes.InvalidSupplier).WithMessage("Supplier ID is required.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithErrorCode(PurchasingErrorCodes.InvalidReturnReason).WithMessage("Return reason is required.")
            .MaximumLength(500).WithErrorCode(PurchasingErrorCodes.InvalidReturnReason).WithMessage("Return reason must not exceed 500 characters.");

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithErrorCode(PurchasingErrorCodes.InvalidNotes).WithMessage("Notes must not exceed 2000 characters.")
            .When(x => !string.IsNullOrEmpty(x.Notes));

        RuleFor(x => x.Lines)
            .NotEmpty().WithErrorCode(PurchasingErrorCodes.ReturnMustHaveLines).WithMessage("Supplier return must have at least one line.");

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ProductId)
                .GreaterThan(0).WithErrorCode(PurchasingErrorCodes.InvalidProduct).WithMessage("Product ID is required.");

            line.RuleFor(l => l.WarehouseId)
                .GreaterThan(0).WithErrorCode(PurchasingErrorCodes.InvalidWarehouse).WithMessage("Warehouse ID is required.");

            line.RuleFor(l => l.Quantity)
                .GreaterThan(0).WithErrorCode(PurchasingErrorCodes.InvalidQuantity).WithMessage("Return quantity must be greater than 0.");
        });
    }
}
