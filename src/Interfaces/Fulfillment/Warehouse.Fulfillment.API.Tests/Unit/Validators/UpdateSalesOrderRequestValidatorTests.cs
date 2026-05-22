using FluentAssertions;
using FluentValidation.Results;
using Microsoft.FeatureManagement;
using Moq;
using Warehouse.Fulfillment.API.Validators;
using Warehouse.Infrastructure.Caching;
using Warehouse.ServiceModel.Requests.Fulfillment;

namespace Warehouse.Fulfillment.API.Tests.Unit.Validators;

/// <summary>
/// Unit tests for <see cref="UpdateSalesOrderRequestValidator"/> per SDD-FULF-001 section 3.1-3.2.
/// </summary>
[TestFixture]
[Category("SDD-FULF-001")]
public sealed class UpdateSalesOrderRequestValidatorTests
{
    private Mock<INomenclatureResolver> _mockNomenclatureResolver = null!;
    private Mock<IFeatureManager> _mockFeatureManager = null!;
    private UpdateSalesOrderRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _mockNomenclatureResolver = new Mock<INomenclatureResolver>();
        _mockFeatureManager = new Mock<IFeatureManager>();
        _mockFeatureManager.Setup(m => m.IsEnabledAsync(It.IsAny<string>())).ReturnsAsync(false);
        _sut = new UpdateSalesOrderRequestValidator(
            _mockNomenclatureResolver.Object,
            _mockFeatureManager.Object);
    }

    private static UpdateSalesOrderRequest BuildValidRequest() => new()
    {
        WarehouseId = 1,
        ShippingStreetLine1 = "123 Main St",
        ShippingCity = "Springfield",
        ShippingPostalCode = "62704",
        ShippingCountryCode = "US",
        BillingStreetLine1 = "123 Main St",
        BillingCity = "Springfield",
        BillingPostalCode = "62704",
        BillingCountryCode = "US"
    };

    [Test]
    public async Task Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest();

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public async Task Validate_ZeroWarehouseId_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { WarehouseId = 0 };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_WAREHOUSE");
    }

    [Test]
    public async Task Validate_PastShipDate_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            RequestedShipDate = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(-1))
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_SHIP_DATE");
    }

    [Test]
    public async Task Validate_FutureShipDate_ReturnsValid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            RequestedShipDate = DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(5))
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public async Task Validate_EmptyShippingStreetLine1_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { ShippingStreetLine1 = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "ShippingStreetLine1");
    }

    [Test]
    public async Task Validate_ShippingStreetLine1TooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            ShippingStreetLine1 = new string('S', 201)
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_SHIPPING_ADDRESS");
    }

    [Test]
    public async Task Validate_ShippingStreetLine2TooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            ShippingStreetLine2 = new string('S', 201)
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_SHIPPING_ADDRESS");
    }

    [Test]
    public async Task Validate_EmptyShippingCity_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { ShippingCity = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "ShippingCity");
    }

    [Test]
    public async Task Validate_ShippingCityTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            ShippingCity = new string('C', 101)
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_SHIPPING_ADDRESS");
    }

    [Test]
    public async Task Validate_ShippingStateProvinceTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            ShippingStateProvince = new string('S', 101)
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_SHIPPING_ADDRESS");
    }

    [Test]
    public async Task Validate_EmptyShippingPostalCode_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { ShippingPostalCode = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "ShippingPostalCode");
    }

    [Test]
    public async Task Validate_ShippingPostalCodeTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            ShippingPostalCode = new string('1', 21)
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_SHIPPING_ADDRESS");
    }

    [Test]
    public async Task Validate_EmptyShippingCountryCode_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { ShippingCountryCode = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_SHIPPING_ADDRESS");
    }

    [Test]
    public async Task Validate_ShippingCountryCodeWrongLength_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { ShippingCountryCode = "USA" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_SHIPPING_ADDRESS");
    }

    [Test]
    public async Task Validate_EmptyBillingStreetLine1_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { BillingStreetLine1 = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "BillingStreetLine1");
    }

    [Test]
    public async Task Validate_BillingStreetLine1TooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            BillingStreetLine1 = new string('S', 201)
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_BILLING_ADDRESS");
    }

    [Test]
    public async Task Validate_BillingStreetLine2TooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            BillingStreetLine2 = new string('S', 201)
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_BILLING_ADDRESS");
    }

    [Test]
    public async Task Validate_EmptyBillingCity_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { BillingCity = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "BillingCity");
    }

    [Test]
    public async Task Validate_BillingCityTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            BillingCity = new string('C', 101)
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_BILLING_ADDRESS");
    }

    [Test]
    public async Task Validate_BillingStateProvinceTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            BillingStateProvince = new string('S', 101)
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_BILLING_ADDRESS");
    }

    [Test]
    public async Task Validate_EmptyBillingPostalCode_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { BillingPostalCode = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "BillingPostalCode");
    }

    [Test]
    public async Task Validate_BillingPostalCodeTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with
        {
            BillingPostalCode = new string('1', 21)
        };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_BILLING_ADDRESS");
    }

    [Test]
    public async Task Validate_EmptyBillingCountryCode_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { BillingCountryCode = "" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_BILLING_ADDRESS");
    }

    [Test]
    public async Task Validate_BillingCountryCodeWrongLength_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { BillingCountryCode = "USA" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_BILLING_ADDRESS");
    }

    [Test]
    public async Task Validate_NotesTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { Notes = new string('N', 2001) };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_NOTES");
    }

    [Test]
    public async Task Validate_NotesAtMaxLength_ReturnsValid()
    {
        // Arrange
        UpdateSalesOrderRequest request = BuildValidRequest() with { Notes = new string('N', 2000) };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public async Task Validate_NomenclatureValidationEnabledAndCountryInvalid_ReturnsInvalid()
    {
        // Arrange
        _mockFeatureManager.Setup(m => m.IsEnabledAsync(It.IsAny<string>())).ReturnsAsync(true);
        _mockNomenclatureResolver
            .Setup(r => r.ValidateCountryCodeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        UpdateSalesOrderRequest request = BuildValidRequest() with { ShippingCountryCode = "XX" };

        // Act
        ValidationResult result = await _sut.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == "INVALID_COUNTRY_CODE");
    }
}
