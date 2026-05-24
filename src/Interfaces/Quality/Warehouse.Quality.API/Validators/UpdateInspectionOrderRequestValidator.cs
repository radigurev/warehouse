using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Validators;

/// <summary>
/// Validates <see cref="UpdateInspectionOrderRequest"/>.
/// </summary>
public sealed class UpdateInspectionOrderRequestValidator : AbstractValidator<UpdateInspectionOrderRequest>
{
    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public UpdateInspectionOrderRequestValidator()
    {
        RuleFor(x => x.WarehouseId)
            .GreaterThan(0).WithErrorCode(QualityErrorCodes.InvalidWarehouse).WithMessage("Warehouse ID is required.");

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithErrorCode(QualityErrorCodes.InvalidNotes).WithMessage("Notes must be 2000 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}
