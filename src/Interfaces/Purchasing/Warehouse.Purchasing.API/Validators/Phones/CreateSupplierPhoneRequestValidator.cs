using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Validators.Phones;

/// <summary>
/// Validates the create supplier phone request payload per SDD-PURCH-001 section 3.4.
/// Mirrors the Customer phone validator since the contact entity shape is identical.
/// </summary>
public sealed class CreateSupplierPhoneRequestValidator : AbstractValidator<CreateSupplierPhoneRequest>
{
    private static readonly string[] AllowedPhoneTypes = ["Mobile", "Landline", "Fax"];

    /// <summary>
    /// Initializes validation rules for supplier phone creation.
    /// </summary>
    public CreateSupplierPhoneRequestValidator()
    {
        RuleFor(x => x.PhoneType)
            .NotEmpty().WithErrorCode(PurchasingErrorCodes.InvalidPhoneType).WithMessage("Phone type is required.")
            .Must(type => AllowedPhoneTypes.Contains(type, StringComparer.OrdinalIgnoreCase))
            .WithErrorCode(PurchasingErrorCodes.InvalidPhoneType)
            .WithMessage("Phone type must be one of: Mobile, Landline, Fax.");

        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithErrorCode(PurchasingErrorCodes.InvalidPhoneNumber).WithMessage("Phone number is required.")
            .MinimumLength(5).WithErrorCode(PurchasingErrorCodes.InvalidPhoneNumber).WithMessage("Phone number must be at least 5 characters.")
            .MaximumLength(20).WithErrorCode(PurchasingErrorCodes.InvalidPhoneNumber).WithMessage("Phone number must not exceed 20 characters.")
            .Matches(@"^\+?[\d\s\-\(\)]+$").WithErrorCode(PurchasingErrorCodes.InvalidPhoneNumber).WithMessage("Phone number format is invalid.");

        RuleFor(x => x.Extension)
            .MaximumLength(10).WithErrorCode(PurchasingErrorCodes.InvalidExtension).WithMessage("Extension must not exceed 10 characters.")
            .Matches("^[0-9]*$").WithErrorCode(PurchasingErrorCodes.InvalidExtension).WithMessage("Extension must contain digits only.")
            .When(x => !string.IsNullOrEmpty(x.Extension));
    }
}
