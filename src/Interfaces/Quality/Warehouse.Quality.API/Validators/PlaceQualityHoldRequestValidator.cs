using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Validators;

/// <summary>
/// Validates <see cref="PlaceQualityHoldRequest"/> per SDD-QUAL-001 §3.5.
/// </summary>
public sealed class PlaceQualityHoldRequestValidator : AbstractValidator<PlaceQualityHoldRequest>
{
    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public PlaceQualityHoldRequestValidator()
    {
        RuleFor(x => x.ProductId)
            .GreaterThan(0).WithErrorCode(QualityErrorCodes.InvalidInputProduct).WithMessage("Product ID is required.");

        RuleFor(x => x.BatchId)
            .GreaterThan(0).WithErrorCode(QualityErrorCodes.InvalidBatch).WithMessage("Batch ID is required.");

        RuleFor(x => x.WarehouseId)
            .GreaterThan(0).WithErrorCode(QualityErrorCodes.InvalidWarehouse).WithMessage("Warehouse ID is required.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithErrorCode(QualityErrorCodes.InvalidHoldReason).WithMessage("Hold reason is required.")
            .MaximumLength(200).WithErrorCode(QualityErrorCodes.InvalidHoldReason).WithMessage("Hold reason must be 1–200 characters.");

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithErrorCode(QualityErrorCodes.InvalidNotes).WithMessage("Notes must be 2000 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}
