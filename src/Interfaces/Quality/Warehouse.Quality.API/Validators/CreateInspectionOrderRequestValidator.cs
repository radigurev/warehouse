using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.Quality.API.Constants;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Validators;

/// <summary>
/// Validates <see cref="CreateInspectionOrderRequest"/> per SDD-QUAL-001 §3.2.
/// </summary>
public sealed class CreateInspectionOrderRequestValidator : AbstractValidator<CreateInspectionOrderRequest>
{
    private static readonly HashSet<string> AllowedTriggers =
    [
        InspectionTriggerSource.Manual,
        InspectionTriggerSource.GoodsReceipt,
        InspectionTriggerSource.ProductionOutput
    ];

    private static readonly HashSet<string> AllowedSourceTypes =
    [
        InspectionSourceReferenceType.GoodsReceipt,
        InspectionSourceReferenceType.ProductionOrder
    ];

    /// <summary>
    /// Initializes validation rules.
    /// </summary>
    public CreateInspectionOrderRequestValidator()
    {
        RuleFor(x => x.TriggerSource)
            .NotEmpty().WithErrorCode(QualityErrorCodes.InvalidTriggerSource).WithMessage("Trigger source is required.")
            .Must(t => AllowedTriggers.Contains(t)).WithErrorCode(QualityErrorCodes.InvalidTriggerSource).WithMessage("Trigger source must be Manual, GoodsReceipt, or ProductionOutput.");

        RuleFor(x => x.WarehouseId)
            .GreaterThan(0).WithErrorCode(QualityErrorCodes.InvalidWarehouse).WithMessage("Warehouse ID is required.");

        RuleFor(x => x.SourceReferenceType)
            .Must(t => t is null || AllowedSourceTypes.Contains(t)).WithErrorCode(QualityErrorCodes.InvalidSourceReference).WithMessage("Source reference type must be GoodsReceipt or ProductionOrder.");

        RuleFor(x => x)
            .Must(x => x.TriggerSource == InspectionTriggerSource.Manual
                || (!string.IsNullOrWhiteSpace(x.SourceReferenceType) && x.SourceReferenceId.HasValue && x.SourceReferenceId.Value > 0))
            .WithErrorCode(QualityErrorCodes.InvalidSourceReference)
            .WithMessage("Source reference type and ID are required when trigger source is not Manual.");

        RuleFor(x => x.Notes)
            .MaximumLength(2000).WithErrorCode(QualityErrorCodes.InvalidNotes).WithMessage("Notes must be 2000 characters or fewer.")
            .When(x => !string.IsNullOrEmpty(x.Notes));
    }
}
