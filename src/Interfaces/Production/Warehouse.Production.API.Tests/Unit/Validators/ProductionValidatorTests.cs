using FluentAssertions;
using FluentValidation.Results;
using Warehouse.Common.ErrorCodes;
using Warehouse.Production.API.Validators;
using Warehouse.ServiceModel.Requests.Production;

namespace Warehouse.Production.API.Tests.Unit.Validators;

/// <summary>
/// Validation tests for <see cref="CreateProductionOrderRequestValidator"/> per SDD-PROD-001 §3.1.
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class CreateProductionOrderRequestValidatorTests
{
    private CreateProductionOrderRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new CreateProductionOrderRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        CreateProductionOrderRequest request = BuildValidRequest();

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ZeroBomId_ReturnsInvalid()
    {
        // Arrange
        CreateProductionOrderRequest request = BuildValidRequest() with { BomId = 0 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.BomNotFound);
    }

    [Test]
    public void Validate_ZeroWarehouseId_ReturnsInvalid()
    {
        // Arrange
        CreateProductionOrderRequest request = BuildValidRequest() with { DestinationWarehouseId = 0 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == InventoryErrorCodes.InvalidWarehouse);
    }

    [Test]
    public void Validate_ZeroPlannedOutputQuantity_ReturnsInvalid()
    {
        // Arrange
        CreateProductionOrderRequest request = BuildValidRequest() with { PlannedOutputQuantity = 0m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidQuantity);
    }

    [Test]
    public void Validate_ZeroParentProductId_ReturnsInvalid()
    {
        // Arrange
        CreateProductionOrderRequest request = BuildValidRequest() with { ParentProductId = 0 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.InvalidOutputProduct);
    }

    [Test]
    public void Validate_PlannedEndBeforeStart_ReturnsInvalid()
    {
        // Arrange
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        CreateProductionOrderRequest request = BuildValidRequest() with
        {
            PlannedStartDate = today.AddDays(5),
            PlannedEndDate = today.AddDays(3)
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.InvalidDate);
    }

    private static CreateProductionOrderRequest BuildValidRequest()
    {
        return new CreateProductionOrderRequest
        {
            ParentProductId = 100,
            BomId = 1,
            PlannedOutputQuantity = 10m,
            WorkCenterId = 1,
            DestinationWarehouseId = 1
        };
    }
}

/// <summary>
/// Validation tests for <see cref="UpdateProductionOrderHeaderRequestValidator"/> per SDD-PROD-001 §3.1.
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class UpdateProductionOrderHeaderRequestValidatorTests
{
    private UpdateProductionOrderHeaderRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new UpdateProductionOrderHeaderRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        UpdateProductionOrderHeaderRequest request = new()
        {
            PlannedOutputQuantity = 10m,
            WorkCenterId = 1,
            DestinationWarehouseId = 1
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ZeroPlannedOutputQuantity_ReturnsInvalid()
    {
        // Arrange
        UpdateProductionOrderHeaderRequest request = new()
        {
            PlannedOutputQuantity = 0m,
            WorkCenterId = 1,
            DestinationWarehouseId = 1
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidQuantity);
    }
}

/// <summary>
/// Validation tests for <see cref="CreateProductionOrderLineRequestValidator"/>.
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class CreateProductionOrderLineRequestValidatorTests
{
    private CreateProductionOrderLineRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new CreateProductionOrderLineRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        CreateProductionOrderLineRequest request = new() { ProductId = 1, PlannedQuantity = 5m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ZeroProductId_ReturnsInvalid()
    {
        // Arrange
        CreateProductionOrderLineRequest request = new() { ProductId = 0, PlannedQuantity = 5m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.InvalidInputProduct);
    }

    [Test]
    public void Validate_ZeroQuantity_ReturnsInvalid()
    {
        // Arrange
        CreateProductionOrderLineRequest request = new() { ProductId = 1, PlannedQuantity = 0m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidQuantity);
    }
}

/// <summary>
/// Validation tests for <see cref="UpdateProductionOrderLineRequestValidator"/>.
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class UpdateProductionOrderLineRequestValidatorTests
{
    private UpdateProductionOrderLineRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new UpdateProductionOrderLineRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        UpdateProductionOrderLineRequest request = new() { PlannedQuantity = 5m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ZeroQuantity_ReturnsInvalid()
    {
        // Arrange
        UpdateProductionOrderLineRequest request = new() { PlannedQuantity = 0m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidQuantity);
    }

    [Test]
    public void Validate_NotesTooLong_ReturnsInvalid()
    {
        // Arrange
        UpdateProductionOrderLineRequest request = new() { PlannedQuantity = 5m, Notes = new string('N', 501) };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidLineNotes);
    }
}

/// <summary>
/// Validation tests for <see cref="RecordMaterialConsumptionRequestValidator"/>.
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class RecordMaterialConsumptionRequestValidatorTests
{
    private RecordMaterialConsumptionRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new RecordMaterialConsumptionRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        RecordMaterialConsumptionRequest request = new()
        {
            ProductionOrderLineId = 1,
            ProductId = 1,
            Quantity = 5m
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ZeroQuantity_ReturnsInvalid()
    {
        // Arrange
        RecordMaterialConsumptionRequest request = new()
        {
            ProductionOrderLineId = 1,
            ProductId = 1,
            Quantity = 0m
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidQuantity);
    }

    [Test]
    public void Validate_ZeroLineId_ReturnsInvalid()
    {
        // Arrange
        RecordMaterialConsumptionRequest request = new()
        {
            ProductionOrderLineId = 0,
            ProductId = 1,
            Quantity = 1m
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.InvalidInputProduct);
    }
}

/// <summary>
/// Validation tests for <see cref="RecordProductionOutputRequestValidator"/>.
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class RecordProductionOutputRequestValidatorTests
{
    private RecordProductionOutputRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new RecordProductionOutputRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = 1,
            ProductId = 1,
            Quantity = 1m
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_ZeroQuantity_ReturnsInvalid()
    {
        // Arrange
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = 1,
            ProductId = 1,
            Quantity = 0m
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == PurchasingErrorCodes.InvalidQuantity);
    }

    [Test]
    public void Validate_ZeroLineId_ReturnsInvalid()
    {
        // Arrange
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = 0,
            ProductId = 1,
            Quantity = 1m
        };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.InvalidOutputProduct);
    }
}

/// <summary>
/// Validation tests for <see cref="CreateWorkCenterRequestValidator"/>.
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class CreateWorkCenterRequestValidatorTests
{
    private CreateWorkCenterRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new CreateWorkCenterRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        CreateWorkCenterRequest request = new() { Code = "WC-01", Name = "Line 1", WarehouseId = 1 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_EmptyCode_ReturnsInvalid()
    {
        // Arrange
        CreateWorkCenterRequest request = new() { Code = string.Empty, Name = "Line 1", WarehouseId = 1 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.InvalidWorkCenterCode);
    }

    [Test]
    public void Validate_CodeTooLong_ReturnsInvalid()
    {
        // Arrange
        CreateWorkCenterRequest request = new() { Code = new string('A', 21), Name = "Line 1", WarehouseId = 1 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.InvalidWorkCenterCode);
    }

    [Test]
    public void Validate_InvalidCodeCharacters_ReturnsInvalid()
    {
        // Arrange
        CreateWorkCenterRequest request = new() { Code = "WC 01!", Name = "Line 1", WarehouseId = 1 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.InvalidWorkCenterCode);
    }

    [Test]
    public void Validate_NegativeCapacity_ReturnsInvalid()
    {
        // Arrange
        CreateWorkCenterRequest request = new() { Code = "WC-01", Name = "Line 1", WarehouseId = 1, CapacityPerHour = -1m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.InvalidCapacity);
    }
}

/// <summary>
/// Validation tests for <see cref="UpdateWorkCenterRequestValidator"/>.
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class UpdateWorkCenterRequestValidatorTests
{
    private UpdateWorkCenterRequestValidator _sut = null!;

    [SetUp]
    public void SetUp()
    {
        _sut = new UpdateWorkCenterRequestValidator();
    }

    [Test]
    public void Validate_ValidRequest_ReturnsValid()
    {
        // Arrange
        UpdateWorkCenterRequest request = new() { Name = "Line 1", WarehouseId = 1 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Test]
    public void Validate_EmptyName_ReturnsInvalid()
    {
        // Arrange
        UpdateWorkCenterRequest request = new() { Name = "", WarehouseId = 1 };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.InvalidWorkCenterName);
    }

    [Test]
    public void Validate_NegativeCapacity_ReturnsInvalid()
    {
        // Arrange
        UpdateWorkCenterRequest request = new() { Name = "Line 1", WarehouseId = 1, CapacityPerHour = -5m };

        // Act
        ValidationResult result = _sut.Validate(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorCode == ProductionErrorCodes.InvalidCapacity);
    }
}
