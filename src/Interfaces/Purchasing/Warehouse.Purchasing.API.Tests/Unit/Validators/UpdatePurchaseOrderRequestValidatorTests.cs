using FluentAssertions;
using FluentValidation.Results;
using Warehouse.Common.ErrorCodes;
using Warehouse.Purchasing.API.Validators;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Tests.Unit.Validators;

/// <summary>
/// Unit tests for <see cref="UpdatePurchaseOrderRequestValidator"/> per SDD-PURCH-001 section 3.6-3.7.
/// </summary>
[TestFixture]
[Category("SDD-PURCH-001")]
public sealed class UpdatePurchaseOrderRequestValidatorTests
{
    private UpdatePurchaseOrderRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new UpdatePurchaseOrderRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        UpdatePurchaseOrderRequest request = new() { DestinationWarehouseId = 1 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ZeroDestinationWarehouseId_ReturnsInvalid()
    {
        // Arrange
        UpdatePurchaseOrderRequest request = new() { DestinationWarehouseId = 0 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidWarehouse);
    }

    [Test]
    public void Validate_NegativeDestinationWarehouseId_ReturnsInvalid()
    {
        // Arrange
        UpdatePurchaseOrderRequest request = new() { DestinationWarehouseId = -1 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidWarehouse);
    }

    [Test]
    public void Validate_TodayDeliveryDate_ReturnsValid()
    {
        // Arrange
        UpdatePurchaseOrderRequest request = new()
        {
            DestinationWarehouseId = 1,
            ExpectedDeliveryDate = DateOnly.FromDateTime(DateTime.UtcNow.Date)
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_FutureDeliveryDate_ReturnsValid()
    {
        // Arrange
        UpdatePurchaseOrderRequest request = new()
        {
            DestinationWarehouseId = 1,
            ExpectedDeliveryDate = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(7))
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_PastDeliveryDate_ReturnsInvalid()
    {
        // Arrange
        UpdatePurchaseOrderRequest request = new()
        {
            DestinationWarehouseId = 1,
            ExpectedDeliveryDate = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(-1))
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidDeliveryDate);
    }

    [Test]
    public void Validate_NullDeliveryDate_SkipsRule()
    {
        // Arrange
        UpdatePurchaseOrderRequest request = new()
        {
            DestinationWarehouseId = 1,
            ExpectedDeliveryDate = null
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_NotesAtMaxLength_ReturnsValid()
    {
        // Arrange
        UpdatePurchaseOrderRequest request = new()
        {
            DestinationWarehouseId = 1,
            Notes = new string('N', 2000)
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_NotesTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdatePurchaseOrderRequest request = new()
        {
            DestinationWarehouseId = 1,
            Notes = new string('N', 2001)
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidNotes);
    }

    [Test]
    public void Validate_NullNotes_SkipsRule()
    {
        // Arrange
        UpdatePurchaseOrderRequest request = new()
        {
            DestinationWarehouseId = 1,
            Notes = null
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }
}
