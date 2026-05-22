using FluentAssertions;
using FluentValidation.Results;
using Warehouse.Common.ErrorCodes;
using Warehouse.Purchasing.API.Validators.Emails;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Tests.Unit.Validators.Emails;

/// <summary>
/// Unit tests for <see cref="CreateSupplierEmailRequestValidator"/> per SDD-PURCH-001 section 3.5.
/// </summary>
[TestFixture]
[Category("SDD-PURCH-001")]
public sealed class CreateSupplierEmailRequestValidatorTests
{
    private CreateSupplierEmailRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new CreateSupplierEmailRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        CreateSupplierEmailRequest request = new()
        {
            EmailType = "General",
            EmailAddress = "supplier@example.com"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_EmptyEmailType_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierEmailRequest request = new()
        {
            EmailType = "",
            EmailAddress = "supplier@example.com"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidEmailType);
    }

    [Test]
    public void Validate_InvalidEmailType_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierEmailRequest request = new()
        {
            EmailType = "Marketing",
            EmailAddress = "supplier@example.com"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidEmailType);
    }

    [TestCase("General")]
    [TestCase("Billing")]
    [TestCase("Support")]
    [TestCase("general")]
    [TestCase("BILLING")]
    public void Validate_AllowedEmailType_ReturnsValid(string emailType)
    {
        // Arrange
        CreateSupplierEmailRequest request = new()
        {
            EmailType = emailType,
            EmailAddress = "supplier@example.com"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_EmptyEmailAddress_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierEmailRequest request = new()
        {
            EmailType = "General",
            EmailAddress = ""
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidEmail);
    }

    [Test]
    public void Validate_InvalidEmailFormat_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierEmailRequest request = new()
        {
            EmailType = "General",
            EmailAddress = "not-an-email"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidEmail);
    }

    [Test]
    public void Validate_EmailAddressTooLong_ReturnsInvalid()
    {
        // Arrange
        string localPart = new string('a', 260);
        CreateSupplierEmailRequest request = new()
        {
            EmailType = "General",
            EmailAddress = $"{localPart}@example.com"
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidEmail);
    }
}
