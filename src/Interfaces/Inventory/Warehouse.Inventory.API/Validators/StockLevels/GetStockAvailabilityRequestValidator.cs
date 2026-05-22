using FluentValidation;
using Warehouse.Common.ErrorCodes;
using Warehouse.ServiceModel.Requests.Inventory;

namespace Warehouse.Inventory.API.Validators.StockLevels;

/// <summary>
/// Validates the warehouse-wide stock availability query (CHG-ENH-007 §7.2.1).
/// Both query identifiers MUST be greater than zero; malformed input is mapped to
/// the per-resource error codes <c>INVALID_WAREHOUSE</c> and <c>INVALID_PRODUCT</c>.
/// </summary>
public sealed class GetStockAvailabilityRequestValidator : AbstractValidator<GetStockAvailabilityRequest>
{
    /// <summary>
    /// Initializes the validation rules for warehouse/product query identifiers.
    /// </summary>
    public GetStockAvailabilityRequestValidator()
    {
        RuleFor(x => x.WarehouseId)
            .GreaterThan(0)
            .WithErrorCode(InventoryErrorCodes.InvalidWarehouse)
            .WithMessage("warehouseId must be a positive integer.");

        RuleFor(x => x.ProductId)
            .GreaterThan(0)
            .WithErrorCode(InventoryErrorCodes.InvalidProduct)
            .WithMessage("productId must be a positive integer.");
    }
}
