using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.Quality.API.Constants;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Validators;

/// <summary>
/// Validates <see cref="LinkProductQualityTestRequest"/> per CHG-FEAT-010 §3 V2/V3.
/// </summary>
public sealed class LinkProductQualityTestRequestValidator : AbstractValidator<LinkProductQualityTestRequest>
{
    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public LinkProductQualityTestRequestValidator()
    {
        RuleFor(x => x.QualityTestId)
            .GreaterThan(0)
            .WithErrorCode(QualityErrorCodes.QtNotFound)
            .WithMessage("Quality test id must be greater than zero.");

        RuleFor(x => x.RequiredOn)
            .NotEmpty()
            .WithErrorCode(QualityErrorCodes.InvalidQtRequirementScope)
            .WithMessage("requiredOn must be one of: GoodsReceipt, ProductionOutput, Both.")
            .Must(QualityTestRequirementScope.IsValid)
            .WithErrorCode(QualityErrorCodes.InvalidQtRequirementScope)
            .WithMessage("requiredOn must be one of: GoodsReceipt, ProductionOutput, Both.");
    }
}
