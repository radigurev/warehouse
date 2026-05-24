using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Validators;

/// <summary>
/// Validates <see cref="ReleaseQualityHoldRequest"/>.
/// </summary>
public sealed class ReleaseQualityHoldRequestValidator : AbstractValidator<ReleaseQualityHoldRequest>
{
    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public ReleaseQualityHoldRequestValidator()
    {
        RuleFor(x => x.ReleaseReason)
            .MaximumLength(500).WithErrorCode(QualityErrorCodes.InvalidReleaseReason).WithMessage("Release reason must be 500 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.ReleaseReason));
    }
}
