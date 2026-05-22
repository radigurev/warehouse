using FluentAssertions;
using FluentValidation.Results;
using Warehouse.Common.ErrorCodes;
using Warehouse.Purchasing.API.Validators;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Tests.Unit.Validators;

/// <summary>
/// Unit tests for <see cref="UpdateSupplierRequestValidator"/> per SDD-PURCH-001 section 3.1.
/// </summary>
[TestFixture]
[Category("SDD-PURCH-001")]
public sealed class UpdateSupplierRequestValidatorTests
{
    private UpdateSupplierRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new UpdateSupplierRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "Acme Supplies" };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_EmptyName_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "" };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidSupplierName);
    }

    [Test]
    public void Validate_NameAtMaxLength_ReturnsValid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = new string('A', 200) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_NameTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = new string('A', 201) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidSupplierName);
    }

    [Test]
    public void Validate_TaxIdAtMaxLength_ReturnsValid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "Acme", TaxId = new string('T', 50) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_TaxIdTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "Acme", TaxId = new string('T', 51) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidTaxId);
    }

    [Test]
    public void Validate_NullTaxId_SkipsRule()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "Acme", TaxId = null };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_NegativePaymentTermDays_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "Acme", PaymentTermDays = -1 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidPaymentTerms);
    }

    [Test]
    public void Validate_PaymentTermDaysZero_ReturnsValid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "Acme", PaymentTermDays = 0 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_PaymentTermDays365_ReturnsValid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "Acme", PaymentTermDays = 365 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_PaymentTermDaysExceeds365_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "Acme", PaymentTermDays = 366 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidPaymentTerms);
    }

    [Test]
    public void Validate_NullPaymentTermDays_SkipsRule()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "Acme", PaymentTermDays = null };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_NotesAtMaxLength_ReturnsValid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "Acme", Notes = new string('N', 2000) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_NotesTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSupplierRequest request = new() { Name = "Acme", Notes = new string('N', 2001) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidNotes);
    }
}
