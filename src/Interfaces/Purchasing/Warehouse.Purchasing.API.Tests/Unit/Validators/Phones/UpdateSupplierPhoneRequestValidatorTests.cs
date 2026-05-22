using FluentAssertions;
using FluentValidation.Results;
using Warehouse.Common.ErrorCodes;
using Warehouse.Purchasing.API.Validators.Phones;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Tests.Unit.Validators.Phones;

/// <summary>
/// Unit tests for <see cref="UpdateSupplierPhoneRequestValidator"/> per SDD-PURCH-001 section 3.4.
/// </summary>
[TestFixture]
[Category("SDD-PURCH-001")]
public sealed class UpdateSupplierPhoneRequestValidatorTests
{
    private UpdateSupplierPhoneRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new UpdateSupplierPhoneRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = "+1 555-1234"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_EmptyPhoneType_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "",
            PhoneNumber = "+15551234"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidPhoneType);
    }

    [Test]
    public void Validate_InvalidPhoneType_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Pager",
            PhoneNumber = "+15551234"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidPhoneType);
    }

    [TestCase("Mobile")]
    [TestCase("Landline")]
    [TestCase("Fax")]
    public void Validate_AllowedPhoneType_ReturnsValid(string phoneType)
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = phoneType,
            PhoneNumber = "+15551234"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_EmptyPhoneNumber_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = ""
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidPhoneNumber);
    }

    [Test]
    public void Validate_PhoneNumberTooShort_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = "1234"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidPhoneNumber);
    }

    [Test]
    public void Validate_PhoneNumberAtMinimumLength_ReturnsValid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = "12345"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_PhoneNumberAtMaxLength_ReturnsValid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = new string('1', 20)
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_PhoneNumberTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = new string('1', 21)
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidPhoneNumber);
    }

    [Test]
    public void Validate_PhoneNumberInvalidFormat_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = "abc12345"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidPhoneNumber);
    }

    [Test]
    public void Validate_ExtensionAtMaxLength_ReturnsValid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = "+15551234",
            Extension = "1234567890"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ExtensionTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = "+15551234",
            Extension = "12345678901"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidExtension);
    }

    [Test]
    public void Validate_ExtensionWithNonDigits_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = "+15551234",
            Extension = "12a3"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidExtension);
    }

    [Test]
    public void Validate_NullExtension_SkipsRule()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = "+15551234",
            Extension = null
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_IsPrimaryFlagIgnored_ReturnsValid()
    {
        // Arrange
        UpdateSupplierPhoneRequest request = new()
        {
            PhoneType = "Mobile",
            PhoneNumber = "+15551234",
            IsPrimary = true
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }
}
