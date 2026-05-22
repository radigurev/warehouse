using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Validators.Emails;

/// <summary>
/// Validates the create supplier email request payload per SDD-PURCH-001 section 3.5.
/// Mirrors the Customer email validator since the contact entity shape is identical.
/// </summary>
public sealed class CreateSupplierEmailRequestValidator : AbstractValidator<CreateSupplierEmailRequest>
{
    private static readonly string[] AllowedEmailTypes = ["General", "Billing", "Support"];

    /// <summary>
    /// Initializes validation rules for supplier email creation.
    /// </summary>
    public CreateSupplierEmailRequestValidator()
    {
        RuleFor(x => x.EmailType)
            .NotEmpty().WithErrorCode(PurchasingErrorCodes.InvalidEmailType).WithMessage("Email type is required.")
            .Must(type => AllowedEmailTypes.Contains(type, StringComparer.OrdinalIgnoreCase))
            .WithErrorCode(PurchasingErrorCodes.InvalidEmailType)
            .WithMessage("Email type must be one of: General, Billing, Support.");

        RuleFor(x => x.EmailAddress)
            .NotEmpty().WithErrorCode(PurchasingErrorCodes.InvalidEmail).WithMessage("Email address is required.")
            .MaximumLength(256).WithErrorCode(PurchasingErrorCodes.InvalidEmail).WithMessage("Email address must not exceed 256 characters.")
            .EmailAddress().WithErrorCode(PurchasingErrorCodes.InvalidEmail).WithMessage("Email address format is invalid.");
    }
}
