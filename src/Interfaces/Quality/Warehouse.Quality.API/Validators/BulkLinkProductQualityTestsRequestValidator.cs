using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.Quality.API.Constants;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Validators;

/// <summary>
/// Validates the admin bulk-link payload (<see cref="BulkLinkProductQualityTestsRequest"/>)
/// per CHG-FEAT-010 migration plan.
/// </summary>
public sealed class BulkLinkProductQualityTestsRequestValidator : AbstractValidator<BulkLinkProductQualityTestsRequest>
{
    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public BulkLinkProductQualityTestsRequestValidator()
    {
        RuleFor(x => x.ProductIds)
            .NotNull()
            .WithErrorCode(QualityErrorCodes.InvalidInputProduct)
            .WithMessage("productIds is required.")
            .Must(ids => ids != null && ids.Count > 0)
            .WithErrorCode(QualityErrorCodes.InvalidInputProduct)
            .WithMessage("productIds must contain at least one identifier.");

        RuleFor(x => x.QualityTestIds)
            .NotNull()
            .WithErrorCode(QualityErrorCodes.QtNotFound)
            .WithMessage("qualityTestIds is required.")
            .Must(ids => ids != null && ids.Count > 0)
            .WithErrorCode(QualityErrorCodes.QtNotFound)
            .WithMessage("qualityTestIds must contain at least one identifier.");

        RuleFor(x => x.RequiredOn)
            .NotEmpty()
            .WithErrorCode(QualityErrorCodes.InvalidQtRequirementScope)
            .WithMessage("requiredOn must be one of: GoodsReceipt, ProductionOutput, Both.")
            .Must(QualityTestRequirementScope.IsValid)
            .WithErrorCode(QualityErrorCodes.InvalidQtRequirementScope)
            .WithMessage("requiredOn must be one of: GoodsReceipt, ProductionOutput, Both.");
    }
}
