using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Validators;

/// <summary>
/// Validates the update supplier category request payload per SDD-PURCH-001 section 3.2.
/// Mirrors <see cref="CreateSupplierCategoryRequestValidator"/> rules for the editable fields.
/// </summary>
public sealed class UpdateSupplierCategoryRequestValidator : AbstractValidator<UpdateSupplierCategoryRequest>
{
    /// <summary>
    /// Initializes validation rules for supplier category update.
    /// </summary>
    public UpdateSupplierCategoryRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(PurchasingErrorCodes.InvalidCategoryName).WithMessage("Category name is required.")
            .MaximumLength(100).WithErrorCode(PurchasingErrorCodes.InvalidCategoryName).WithMessage("Category name must not exceed 100 characters.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithErrorCode(PurchasingErrorCodes.InvalidCategoryDescription).WithMessage("Description must not exceed 500 characters.")
            .When(x => !string.IsNullOrEmpty(x.Description));
    }
}
