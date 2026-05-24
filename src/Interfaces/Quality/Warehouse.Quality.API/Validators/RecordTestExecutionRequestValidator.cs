using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Validators;

/// <summary>
/// Validates <see cref="RecordTestExecutionRequest"/> per SDD-QUAL-001 §3.4.
/// </summary>
public sealed class RecordTestExecutionRequestValidator : AbstractValidator<RecordTestExecutionRequest>
{
    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public RecordTestExecutionRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => CountSupplied(x) >= 1).WithErrorCode(QualityErrorCodes.ExecutionKindMismatch).WithMessage("One of NumericValue, BooleanValue, or VisualPassed must be supplied.")
            .Must(x => CountSupplied(x) <= 1).WithErrorCode(QualityErrorCodes.ExecutionKindMismatch).WithMessage("Only one of NumericValue, BooleanValue, or VisualPassed may be supplied.");

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithErrorCode(QualityErrorCodes.InvalidNotes).WithMessage("Notes must be 2000 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }

    /// <summary>
    /// Counts how many of the three value fields are supplied.
    /// </summary>
    private static int CountSupplied(RecordTestExecutionRequest request)
    {
        return (request.NumericValue.HasValue ? 1 : 0)
            + (request.BooleanValue.HasValue ? 1 : 0)
            + (request.VisualPassed.HasValue ? 1 : 0);
    }
}
