using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Validators;

/// <summary>
/// Validates <see cref="AddInspectionLineRequest"/> per SDD-QUAL-001 §3.3.
/// </summary>
public sealed class AddInspectionLineRequestValidator : AbstractValidator<AddInspectionLineRequest>
{
    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public AddInspectionLineRequestValidator()
    {
        RuleFor(x => x.QualityTestId)
            .GreaterThan(0).WithErrorCode(QualityErrorCodes.QtNotFound).WithMessage("Quality test ID is required.");

        RuleFor(x => x.ProductId)
            .GreaterThan(0).WithErrorCode(QualityErrorCodes.InvalidInputProduct).WithMessage("Product ID is required.");

        RuleFor(x => x.SampledQuantity)
            .GreaterThanOrEqualTo(0m).WithErrorCode(QualityErrorCodes.InvalidQuantity).WithMessage("Sampled quantity must be 0 or greater.");

        RuleFor(x => x.Notes)
            .MaximumLength(500).WithErrorCode(QualityErrorCodes.InvalidLineNotes).WithMessage("Line notes must be 500 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}
