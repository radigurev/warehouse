using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Production;

namespace Warehouse.Production.API.Validators;

/// <summary>
/// Validates the record material consumption request payload.
/// </summary>
public sealed class RecordMaterialConsumptionRequestValidator : AbstractValidator<RecordMaterialConsumptionRequest>
{
    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public RecordMaterialConsumptionRequestValidator()
    {
        RuleFor(x => x.ProductionOrderLineId)
            .GreaterThan(0).WithErrorCode(ProductionErrorCodes.InvalidInputProduct).WithMessage("Production order line ID is required.");

        RuleFor(x => x.ProductId)
            .GreaterThan(0).WithErrorCode(ProductionErrorCodes.InvalidInputProduct).WithMessage("Product ID is required.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0m).WithErrorCode(PurchasingErrorCodes.InvalidQuantity).WithMessage("Quantity must be greater than 0.");

        RuleFor(x => x.WarehouseId)
            .GreaterThan(0).WithErrorCode(InventoryErrorCodes.InvalidWarehouse).WithMessage("Warehouse ID must be greater than 0 when provided.")
            .When(x => x.WarehouseId.HasValue);

        RuleFor(x => x.Notes)
            .MaximumLength(500).WithErrorCode(PurchasingErrorCodes.InvalidLineNotes).WithMessage("Notes must not exceed 500 characters.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}
