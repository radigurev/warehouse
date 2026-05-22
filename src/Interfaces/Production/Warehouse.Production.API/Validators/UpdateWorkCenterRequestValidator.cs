using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Production;

namespace Warehouse.Production.API.Validators;

/// <summary>
/// Validates the update work center request payload (code is immutable and not validated here).
/// </summary>
public sealed class UpdateWorkCenterRequestValidator : AbstractValidator<UpdateWorkCenterRequest>
{
    /// <summary>
    /// Initializes validation rules for work center updates.
    /// </summary>
    public UpdateWorkCenterRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(ProductionErrorCodes.InvalidWorkCenterName).WithMessage("Work center name is required.")
            .MaximumLength(200).WithErrorCode(ProductionErrorCodes.InvalidWorkCenterName).WithMessage("Work center name must not exceed 200 characters.");

        RuleFor(x => x.WarehouseId)
            .GreaterThan(0).WithErrorCode(InventoryErrorCodes.InvalidWarehouse).WithMessage("Warehouse ID is required.");

        RuleFor(x => x.Description)
            .MaximumLength(1000).WithErrorCode(PurchasingErrorCodes.InvalidCategoryDescription).WithMessage("Description must not exceed 1000 characters.")
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.CapacityPerHour)
            .GreaterThanOrEqualTo(0m).WithErrorCode(ProductionErrorCodes.InvalidCapacity).WithMessage("Capacity-per-hour must be 0 or greater.")
            .When(x => x.CapacityPerHour.HasValue);

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithErrorCode(PurchasingErrorCodes.InvalidNotes).WithMessage("Notes must not exceed 2000 characters.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}
