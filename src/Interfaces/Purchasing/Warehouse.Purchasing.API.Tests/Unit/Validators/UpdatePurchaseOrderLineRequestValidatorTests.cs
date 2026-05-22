using FluentAssertions;
using FluentValidation.Results;
using Warehouse.Common.ErrorCodes;
using Warehouse.Purchasing.API.Validators;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Tests.Unit.Validators;

/// <summary>
/// Unit tests for <see cref="UpdatePurchaseOrderLineRequestValidator"/> per SDD-PURCH-001 section 3.6-3.7.
/// </summary>
[TestFixture]
[Category("SDD-PURCH-001")]
public sealed class UpdatePurchaseOrderLineRequestValidatorTests
{
    private UpdatePurchaseOrderLineRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new UpdatePurchaseOrderLineRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        UpdatePurchaseOrderLineRequest request = new() { OrderedQuantity = 10m, UnitPrice = 5m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ZeroOrderedQuantity_ReturnsInvalid()
    {
        // Arrange
        UpdatePurchaseOrderLineRequest request = new() { OrderedQuantity = 0m, UnitPrice = 5m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidQuantity);
    }

    [Test]
    public void Validate_NegativeOrderedQuantity_ReturnsInvalid()
    {
        // Arrange
        UpdatePurchaseOrderLineRequest request = new() { OrderedQuantity = -1m, UnitPrice = 5m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidQuantity);
    }

    [Test]
    public void Validate_ZeroUnitPrice_ReturnsValid()
    {
        // Arrange
        UpdatePurchaseOrderLineRequest request = new() { OrderedQuantity = 1m, UnitPrice = 0m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_NegativeUnitPrice_ReturnsInvalid()
    {
        // Arrange
        UpdatePurchaseOrderLineRequest request = new() { OrderedQuantity = 1m, UnitPrice = -0.01m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidUnitPrice);
    }

    [Test]
    public void Validate_NotesAtMaxLength_ReturnsValid()
    {
        // Arrange
        UpdatePurchaseOrderLineRequest request = new()
        {
            OrderedQuantity = 1m,
            UnitPrice = 5m,
            Notes = new string('N', 500)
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
        UpdatePurchaseOrderLineRequest request = new()
        {
            OrderedQuantity = 1m,
            UnitPrice = 5m,
            Notes = new string('N', 501)
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidLineNotes);
    }

    [Test]
    public void Validate_NullNotes_SkipsRule()
    {
        // Arrange
        UpdatePurchaseOrderLineRequest request = new()
        {
            OrderedQuantity = 1m,
            UnitPrice = 5m,
            Notes = null
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }
}
