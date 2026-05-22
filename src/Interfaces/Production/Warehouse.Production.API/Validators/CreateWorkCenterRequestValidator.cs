using System.Text.RegularExpressions;
using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Production;

namespace Warehouse.Production.API.Validators;

/// <summary>
/// Validates the create work center request payload.
/// </summary>
public sealed class CreateWorkCenterRequestValidator : AbstractValidator<CreateWorkCenterRequest>
{
    private static readonly Regex CodePattern = new("^[A-Za-z0-9-]+$", RegexOptions.Compiled);

    /// <summary>
    /// Initializes validation rules for work center creation.
    /// </summary>
    public CreateWorkCenterRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithErrorCode(ProductionErrorCodes.InvalidWorkCenterCode).WithMessage("Work center code is required.");

        RuleFor(x => x.Code)
            .MaximumLength(20).WithErrorCode(ProductionErrorCodes.InvalidWorkCenterCode).WithMessage("Work center code must not exceed 20 characters.")
            .Must(c => CodePattern.IsMatch(c!)).WithErrorCode(ProductionErrorCodes.InvalidWorkCenterCode).WithMessage("Work center code must contain only alphanumeric characters and hyphens.")
            .When(x => !string.IsNullOrEmpty(x.Code));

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
