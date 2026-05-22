using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Production;

namespace Warehouse.Production.API.Validators;

/// <summary>
/// Validates the update production order header request payload.
/// </summary>
public sealed class UpdateProductionOrderHeaderRequestValidator : AbstractValidator<UpdateProductionOrderHeaderRequest>
{
    /// <summary>
    /// Initializes validation rules for production order header updates.
    /// </summary>
    public UpdateProductionOrderHeaderRequestValidator()
    {
        RuleFor(x => x.PlannedOutputQuantity)
            .GreaterThan(0m).WithErrorCode(PurchasingErrorCodes.InvalidQuantity).WithMessage("Planned output quantity must be greater than 0.");

        RuleFor(x => x.WorkCenterId)
            .GreaterThan(0).WithErrorCode(ProductionErrorCodes.WorkCenterNotFound).WithMessage("Work center ID is required.");

        RuleFor(x => x.DestinationWarehouseId)
            .GreaterThan(0).WithErrorCode(InventoryErrorCodes.InvalidWarehouse).WithMessage("Destination warehouse ID is required.");

        RuleFor(x => x)
            .Must(x => !x.PlannedEndDate.HasValue || !x.PlannedStartDate.HasValue || x.PlannedEndDate.Value >= x.PlannedStartDate.Value)
            .WithErrorCode(ProductionErrorCodes.InvalidDate).WithMessage("Planned end date must be on or after the planned start date.");

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithErrorCode(PurchasingErrorCodes.InvalidNotes).WithMessage("Notes must not exceed 2000 characters.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}
