using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Production;

namespace Warehouse.Production.API.Validators;

/// <summary>
/// Validates the create production order line request payload.
/// </summary>
public sealed class CreateProductionOrderLineRequestValidator : AbstractValidator<CreateProductionOrderLineRequest>
{
    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public CreateProductionOrderLineRequestValidator()
    {
        RuleFor(x => x.ProductId)
            .GreaterThan(0).WithErrorCode(ProductionErrorCodes.InvalidInputProduct).WithMessage("Product ID is required.");

        RuleFor(x => x.PlannedQuantity)
            .GreaterThan(0m).WithErrorCode(PurchasingErrorCodes.InvalidQuantity).WithMessage("Planned quantity must be greater than 0.");

        RuleFor(x => x.Notes)
            .MaximumLength(500).WithErrorCode(PurchasingErrorCodes.InvalidLineNotes).WithMessage("Line notes must not exceed 500 characters.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}
