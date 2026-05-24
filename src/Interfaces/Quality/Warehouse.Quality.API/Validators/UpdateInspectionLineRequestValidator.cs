using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Validators;

/// <summary>
/// Validates <see cref="UpdateInspectionLineRequest"/>.
/// </summary>
public sealed class UpdateInspectionLineRequestValidator : AbstractValidator<UpdateInspectionLineRequest>
{
    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public UpdateInspectionLineRequestValidator()
    {
        RuleFor(x => x.SampledQuantity)
            .GreaterThanOrEqualTo(0m).WithErrorCode(QualityErrorCodes.InvalidQuantity).WithMessage("Sampled quantity must be 0 or greater.");

        RuleFor(x => x.Notes)
            .MaximumLength(500).WithErrorCode(QualityErrorCodes.InvalidLineNotes).WithMessage("Line notes must be 500 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}
