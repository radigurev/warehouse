using FluentAssertions;
using FluentValidation.Results;
using Warehouse.Common.Enums;
using Warehouse.Inventory.API.Validators;
using Warehouse.ServiceModel.Requests.Inventory;

namespace Warehouse.Inventory.API.Tests.Unit.Validators;

/// <summary>
/// Unit tests for RecordStockMovementRequest validation rules per SDD-INV-002.
/// </summary>
[TestFixture]
[Category("SDD-INV-002")]
public sealed class RecordStockMovementRequestValidatorTests
{
    private RecordStockMovementRequestValidator _validator = null!;

    [SetUp]
    public void SetUp()
    {
        _validator = new RecordStockMovementRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_Passes()
    {
        // Arrange
        RecordStockMovementRequest request = new()
        {
            ProductId = 1,
            WarehouseId = 1,
            Quantity = 10m,
            ReasonCode = StockMovementReason.Receipt
        };

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ZeroProductId_Fails()
    {
        // Arrange
        RecordStockMovementRequest request = new()
        {
            ProductId = 0,
            WarehouseId = 1,
            Quantity = 10m,
            ReasonCode = StockMovementReason.Receipt
        };

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "ProductId" && e.ErrorCode == "INVALID_PRODUCT");
    }

    [Test]
    public void Validate_ZeroQuantity_Fails()
    {
        // Arrange
        RecordStockMovementRequest request = new()
        {
            ProductId = 1,
            WarehouseId = 1,
            Quantity = 0m,
            ReasonCode = StockMovementReason.Receipt
        };

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Quantity" && e.ErrorCode == "INVALID_MOVEMENT_QUANTITY");
    }

    [Test]
    public void Validate_InvalidReasonCode_Fails()
    {
        // Arrange
        RecordStockMovementRequest request = new()
        {
            ProductId = 1,
            WarehouseId = 1,
            Quantity = 10m,
            ReasonCode = (StockMovementReason)999
        };

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "ReasonCode" && e.ErrorCode == "INVALID_REASON_CODE");
    }

    [Test]
    [Category("CHG-FEAT-008")]
    public void RecordStockMovementRequestValidator_SourceEventId_TooLong_FailsWithCode()
    {
        // Arrange — Covers CHG-FEAT-008 §3 Rule V4.
        string oversized = new string('a', 101);
        RecordStockMovementRequest request = new()
        {
            ProductId = 1,
            WarehouseId = 1,
            Quantity = 10m,
            ReasonCode = StockMovementReason.Receipt,
            SourceEventId = oversized
        };

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e =>
            e.PropertyName == "SourceEventId" && e.ErrorCode == "INVALID_SOURCE_EVENT_ID");
    }

    [Test]
    [Category("CHG-FEAT-008")]
    public void RecordStockMovementRequestValidator_SourceEventId_Null_Passes()
    {
        // Arrange — Covers CHG-FEAT-008 §3 Rule V4 back-compat clause.
        RecordStockMovementRequest request = new()
        {
            ProductId = 1,
            WarehouseId = 1,
            Quantity = 10m,
            ReasonCode = StockMovementReason.Receipt,
            SourceEventId = null
        };

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_NegativeQuantity_Passes()
    {
        // Arrange
        RecordStockMovementRequest request = new()
        {
            ProductId = 1,
            WarehouseId = 1,
            Quantity = -5m,
            ReasonCode = StockMovementReason.Shipment
        };

        // Act
        ValidationResult result = _validator.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }
}
