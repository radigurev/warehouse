using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Validators;

/// <summary>
/// Validates <see cref="UpdateQualityTestRequest"/>.
/// </summary>
public sealed class UpdateQualityTestRequestValidator : AbstractValidator<UpdateQualityTestRequest>
{
    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public UpdateQualityTestRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(QualityErrorCodes.InvalidQtName).WithMessage("Quality test name is required.")
            .MaximumLength(200).WithErrorCode(QualityErrorCodes.InvalidQtName).WithMessage("Quality test name must be 200 characters or fewer.");

        RuleFor(x => x.Description)
            .MaximumLength(2000).WithErrorCode(QualityErrorCodes.InvalidQtDescription).WithMessage("Description must be 2000 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.UnitOfMeasure)
            .MaximumLength(20).WithErrorCode(QualityErrorCodes.InvalidUom).WithMessage("Unit of measure must be 20 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.UnitOfMeasure));
    }
}
