using FluentAssertions;
using FluentValidation.Results;
using Microsoft.FeatureManagement;
using Moq;
using Warehouse.Infrastructure.Caching;
using Warehouse.Purchasing.API.Validators;
using Warehouse.ServiceModel.Requests.Purchasing;

namespace Warehouse.Purchasing.API.Tests.Unit.Validators.Addresses;

/// <summary>
/// Unit tests for <see cref="CreateSupplierAddressRequestValidator"/> per SDD-PURCH-001 section 3.3
/// and CHG-ENH-001 (Nomenclature country code validation).
/// </summary>
[TestFixture]
[Category("SDD-PURCH-001")]
public sealed class CreateSupplierAddressRequestValidatorTests
{
    private Mock<IFeatureManager> _mockFeatureManager = null!;
    private Mock<INomenclatureResolver> _mockNomenclatureResolver = null!;
    private CreateSupplierAddressRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockFeatureManager = new Mock<IFeatureManager>();
        _mockFeatureManager.Setup(m => m.IsEnabledAsync(It.IsAny<string>())).ReturnsAsync(false);
        _mockNomenclatureResolver = new Mock<INomenclatureResolver>();
        _sut = new CreateSupplierAddressRequestValidator(
            _mockFeatureManager.Object,
            _mockNomenclatureResolver.Object);
    }

    private static CreateSupplierAddressRequest BuildValidRequest() => new()
    {
        AddressType = "Billing",
        StreetLine1 = "123 Main St",
        City = "Springfield",
        PostalCode = "62704",
        CountryCode = "US"
    };

    [Test]
    public async Task Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest();

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public async Task Validate_EmptyAddressType_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { AddressType = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_ADDRESS_TYPE");
    }

    [Test]
    public async Task Validate_InvalidAddressType_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { AddressType = "Invalid" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_ADDRESS_TYPE");
    }

    [TestCase("Billing")]
    [TestCase("Shipping")]
    [TestCase("Both")]
    [TestCase("billing")]
    public async Task Validate_AllowedAddressType_ReturnsValid(string addressType)
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { AddressType = addressType };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public async Task Validate_EmptyStreetLine1_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { StreetLine1 = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_STREET");
    }

    [Test]
    public async Task Validate_StreetLine1AtMaxLength_ReturnsValid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { StreetLine1 = new string('S', 200) };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public async Task Validate_StreetLine1TooLong_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { StreetLine1 = new string('S', 201) };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_STREET");
    }

    [Test]
    public async Task Validate_StreetLine2TooLong_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { StreetLine2 = new string('S', 201) };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_STREET");
    }

    [Test]
    public async Task Validate_EmptyCity_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { City = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_CITY");
    }

    [Test]
    public async Task Validate_CityTooLong_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { City = new string('C', 101) };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_CITY");
    }

    [Test]
    public async Task Validate_StateProvinceTooLong_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { StateProvince = new string('S', 101) };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_STATE_PROVINCE");
    }

    [Test]
    public async Task Validate_EmptyPostalCode_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { PostalCode = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_POSTAL_CODE");
    }

    [Test]
    public async Task Validate_PostalCodeTooLong_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { PostalCode = new string('1', 21) };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_POSTAL_CODE");
    }

    [Test]
    public async Task Validate_EmptyCountryCode_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { CountryCode = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_COUNTRY_CODE");
    }

    [Test]
    public async Task Validate_CountryCodeWrongLength_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { CountryCode = "USA" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_COUNTRY_CODE");
    }

    [Test]
    public async Task Validate_CountryCodeLowercase_ReturnsInvalid()
    {
        // Arrange
        CreateSupplierAddressRequest request = BuildValidRequest() with { CountryCode = "us" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_COUNTRY_CODE");
    }

    [Test]
    public async Task Validate_NomenclatureValidationEnabledAndCountryInvalid_ReturnsInvalid()
    {
        // Arrange
        _mockFeatureManager.Setup(m => m.IsEnabledAsync(It.IsAny<string>())).ReturnsAsync(true);
        _mockNomenclatureResolver
            .Setup(r => r.ValidateCountryCodeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        CreateSupplierAddressRequest request = BuildValidRequest() with { CountryCode = "XX" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_COUNTRY_CODE");
    }

    [Test]
    public async Task Validate_NomenclatureValidationEnabledAndCountryValid_ReturnsValid()
    {
        // Arrange
        _mockFeatureManager.Setup(m => m.IsEnabledAsync(It.IsAny<string>())).ReturnsAsync(true);
        _mockNomenclatureResolver
            .Setup(r => r.ValidateCountryCodeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        CreateSupplierAddressRequest request = BuildValidRequest();

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public async Task Validate_NomenclatureResolverReturnsNull_FailsOpen()
    {
        // Arrange
        _mockFeatureManager.Setup(m => m.IsEnabledAsync(It.IsAny<string>())).ReturnsAsync(true);
        _mockNomenclatureResolver
            .Setup(r => r.ValidateCountryCodeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((bool?)null);
        CreateSupplierAddressRequest request = BuildValidRequest();

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }
}
