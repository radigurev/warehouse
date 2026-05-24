using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.Quality.API.Constants;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Validators;

/// <summary>
/// Validates <see cref="CreateQualityTestRequest"/> per SDD-QUAL-001 §3.1.
/// </summary>
public sealed class CreateQualityTestRequestValidator : AbstractValidator<CreateQualityTestRequest>
{
    private static readonly HashSet<string> AllowedKinds =
    [
        QualityMeasurementKind.Numeric,
        QualityMeasurementKind.Boolean,
        QualityMeasurementKind.Visual
    ];

    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public CreateQualityTestRequestValidator()
    {
        RuleFor(x => x.Code)
            .MaximumLength(40).WithErrorCode(QualityErrorCodes.InvalidQtCode).WithMessage("Quality test code must be 40 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.Code));

        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(QualityErrorCodes.InvalidQtName).WithMessage("Quality test name is required.")
            .MaximumLength(200).WithErrorCode(QualityErrorCodes.InvalidQtName).WithMessage("Quality test name must be 200 characters or fewer.");

        RuleFor(x => x.Description)
            .MaximumLength(2000).WithErrorCode(QualityErrorCodes.InvalidQtDescription).WithMessage("Description must be 2000 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.MeasurementKind)
            .NotEmpty().WithErrorCode(QualityErrorCodes.InvalidMeasurementKind).WithMessage("Measurement kind is required.")
            .Must(k => AllowedKinds.Contains(k)).WithErrorCode(QualityErrorCodes.InvalidMeasurementKind).WithMessage("Measurement kind must be Numeric, Boolean, or Visual.");

        RuleFor(x => x.UnitOfMeasure)
            .MaximumLength(20).WithErrorCode(QualityErrorCodes.InvalidUom).WithMessage("Unit of measure must be 20 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.UnitOfMeasure));

        RuleFor(x => x.AcceptanceCriteriaJson)
            .NotEmpty().WithErrorCode(QualityErrorCodes.InvalidAcceptanceCriteria).WithMessage("Acceptance criteria payload is required.");
    }
}
