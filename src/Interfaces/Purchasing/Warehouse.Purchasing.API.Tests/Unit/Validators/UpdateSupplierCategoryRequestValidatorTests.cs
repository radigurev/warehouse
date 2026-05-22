using FluentAssertions;
using FluentValidation.Results;
using Warehouse.Common.ErrorCodes;
using Warehouse.Purchasing.API.Validators;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Tests.Unit.Validators;

/// <summary>
/// Unit tests for <see cref="UpdateSupplierCategoryRequestValidator"/> per SDD-PURCH-001 section 3.2.
/// </summary>
[TestFixture]
[Category("SDD-PURCH-001")]
public sealed class UpdateSupplierCategoryRequestValidatorTests
{
    private UpdateSupplierCategoryRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new UpdateSupplierCategoryRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        UpdateSupplierCategoryRequest request = new() { Name = "Electronics" };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_EmptyName_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierCategoryRequest request = new() { Name = "" };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidCategoryName);
    }

    [Test]
    public void Validate_NameAtMaxLength_ReturnsValid()
    {
        // Arrange
        UpdateSupplierCategoryRequest request = new() { Name = new string('C', 100) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_NameTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierCategoryRequest request = new() { Name = new string('C', 101) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidCategoryName);
    }

    [Test]
    public void Validate_DescriptionAtMaxLength_ReturnsValid()
    {
        // Arrange
        UpdateSupplierCategoryRequest request = new() { Name = "Electronics", Description = new string('D', 500) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_DescriptionTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierCategoryRequest request = new() { Name = "Electronics", Description = new string('D', 501) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidCategoryDescription);
    }

    [Test]
    public void Validate_NullDescription_SkipsRule()
    {
        // Arrange
        UpdateSupplierCategoryRequest request = new() { Name = "Electronics", Description = null };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }
}
