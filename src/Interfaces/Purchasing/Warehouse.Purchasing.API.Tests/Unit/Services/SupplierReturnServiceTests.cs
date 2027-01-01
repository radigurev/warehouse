using FluentAssertions;
using MassTransit;
using Moq;
using Warehouse.Common.Enums;
using Warehouse.Common.ErrorCodes;
using Warehouse.Correlation;
using Warehouse.Common.Models;
using Warehouse.Purchasing.API.Interfaces;
using Warehouse.Purchasing.API.Services;
using Warehouse.Purchasing.API.Tests.Fixtures;
using Warehouse.Purchasing.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Purchasing;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Purchasing;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Purchasing.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for supplier return operations: create, confirm, cancel, search, event publishing.
/// <para>Links to specification SDD-PURCH-001.</para>
/// </summary>
[TestFixture]
[Category("SDD-PURCH-001")]
public sealed class SupplierReturnServiceTests : PurchasingTestBase
{
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private Mock<IPurchaseEventService> _mockEventService = null!;
    private Mock<IInventoryClient> _mockInventoryClient = null!;
    private SupplierReturnService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();
        _mockEventService = new Mock<IPurchaseEventService>();
        _mockInventoryClient = new Mock<IInventoryClient>();

        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int whId, int pid, CancellationToken _) => Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
            {
                WarehouseId = whId, ProductId = pid, TotalAvailableQuantity = decimal.MaxValue
            }));

        _sut = new SupplierReturnService(Context, Mapper, _mockPublishEndpoint.Object, _mockCorrelationIdAccessor.Object, _mockEventService.Object, _mockInventoryClient.Object);
    }

    [Test]
    public async Task CreateAsync_ValidRequest_ReturnsCreatedReturn()
    {
        // Arrange
        Supplier supplier = await SeedSupplierAsync(code: "SR-SUPP-001").ConfigureAwait(false);
        CreateSupplierReturnRequest request = new()
        {
            SupplierId = supplier.Id,
            Reason = "Defective goods",
            Notes = "Multiple defects found",
            Lines =
            [
                new CreateSupplierReturnLineRequest { ProductId = 100, WarehouseId = 1, Quantity = 5m }
            ]
        };

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(nameof(SupplierReturnStatus.Draft));
        result.Value.Reason.Should().Be("Defective goods");
        result.Value.Lines.Should().HaveCount(1);
    }

    [Test]
    public async Task CreateAsync_InactiveSupplier_ReturnsConflict()
    {
        // Arrange
        Supplier supplier = await SeedSupplierAsync(code: "SR-INACT", isActive: false).ConfigureAwait(false);
        CreateSupplierReturnRequest request = new()
        {
            SupplierId = supplier.Id,
            Reason = "Damaged",
            Lines =
            [
                new CreateSupplierReturnLineRequest { ProductId = 100, WarehouseId = 1, Quantity = 5m }
            ]
        };

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("SUPPLIER_INACTIVE");
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task CreateAsync_GeneratesReturnNumber()
    {
        // Arrange
        Supplier supplier = await SeedSupplierAsync(code: "SR-GEN-SUPP").ConfigureAwait(false);
        CreateSupplierReturnRequest request = new()
        {
            SupplierId = supplier.Id,
            Reason = "Damaged",
            Lines =
            [
                new CreateSupplierReturnLineRequest { ProductId = 100, WarehouseId = 1, Quantity = 5m }
            ]
        };

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.ReturnNumber.Should().StartWith($"SR-{DateTime.UtcNow:yyyyMMdd}-");
    }

    [Test]
    public async Task ConfirmAsync_DraftReturn_PublishesSupplierReturnCompletedEvent()
    {
        // Arrange
        Supplier supplier = await SeedSupplierAsync(code: "SR-CONF-SUPP").ConfigureAwait(false);
        PurchaseOrder po = await SeedPurchaseOrderAsync(supplier.Id, status: nameof(PurchaseOrderStatus.Received)).ConfigureAwait(false);
        GoodsReceipt receipt = await SeedGoodsReceiptAsync(po.Id, po.Lines.First().Id).ConfigureAwait(false);
        int receiptLineId = receipt.Lines.First().Id;
        SupplierReturn sr = await SeedSupplierReturnAsync(supplier.Id).ConfigureAwait(false);
        sr.Lines.Add(new SupplierReturnLine { ProductId = 100, WarehouseId = 1, Quantity = 2m, GoodsReceiptLineId = receiptLineId });
        Context.ProductLookups.Add(new ProductLookup { Id = 100, Code = "PROD-100", Name = "Bearing" });
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.ConfirmAsync(sr.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(nameof(SupplierReturnStatus.Confirmed));
        result.Value.ConfirmedAtUtc.Should().NotBeNull();
        _mockPublishEndpoint.Verify(
            x => x.Publish(
                It.Is<SupplierReturnCompletedEvent>(e =>
                    e.Lines.Single(l => l.Quantity == 5m).UnitPrice == null
                    && e.Lines.Single(l => l.Quantity == 2m).UnitPrice == 10m
                    && e.Lines.All(l => l.ProductCode == "PROD-100" && l.ProductName == "Bearing")),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task ConfirmAsync_AlreadyConfirmed_ReturnsConflictError()
    {
        // Arrange
        Supplier supplier = await SeedSupplierAsync(code: "SR-ALRC-SUPP").ConfigureAwait(false);
        SupplierReturn sr = await SeedSupplierReturnAsync(supplier.Id, status: nameof(SupplierReturnStatus.Confirmed)).ConfigureAwait(false);
        sr.ConfirmedAtUtc = DateTime.UtcNow;
        sr.ConfirmedByUserId = 1;
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.ConfirmAsync(sr.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("RETURN_ALREADY_CONFIRMED");
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task CancelAsync_DraftReturn_TransitionsToCancelled()
    {
        // Arrange
        Supplier supplier = await SeedSupplierAsync(code: "SR-CANC-SUPP").ConfigureAwait(false);
        SupplierReturn sr = await SeedSupplierReturnAsync(supplier.Id).ConfigureAwait(false);

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.CancelAsync(sr.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(nameof(SupplierReturnStatus.Cancelled));
    }

    [Test]
    public async Task CancelAsync_ConfirmedReturn_ReturnsConflictError()
    {
        // Arrange
        Supplier supplier = await SeedSupplierAsync(code: "SR-CNCONF-SUPP").ConfigureAwait(false);
        SupplierReturn sr = await SeedSupplierReturnAsync(supplier.Id, status: nameof(SupplierReturnStatus.Confirmed)).ConfigureAwait(false);

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.CancelAsync(sr.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("RETURN_ALREADY_CONFIRMED");
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task GetByIdAsync_ExistingReturn_ReturnsReturnWithLines()
    {
        // Arrange
        Supplier supplier = await SeedSupplierAsync(code: "SR-GET-SUPP").ConfigureAwait(false);
        SupplierReturn sr = await SeedSupplierReturnAsync(supplier.Id).ConfigureAwait(false);

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.GetByIdAsync(sr.Id, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Lines.Should().HaveCount(1);
        result.Value.SupplierName.Should().Be("Test Supplier");
    }

    [Test]
    public async Task SearchAsync_WithFilters_ReturnsFilteredResults()
    {
        // Arrange
        Supplier supplier1 = await SeedSupplierAsync(code: "SR-S1").ConfigureAwait(false);
        Supplier supplier2 = await SeedSupplierAsync(code: "SR-S2").ConfigureAwait(false);
        await SeedSupplierReturnAsync(supplier1.Id).ConfigureAwait(false);
        await SeedSupplierReturnAsync(supplier2.Id).ConfigureAwait(false);
        SearchSupplierReturnsRequest request = new() { SupplierId = supplier1.Id };

        // Act
        Result<PaginatedResponse<SupplierReturnDto>> result = await _sut.SearchAsync(request, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalCount.Should().Be(1);
    }

    [Test]
    public async Task CreateAsync_NoLines_ReturnsValidationError()
    {
        // Arrange
        Supplier supplier = await SeedSupplierAsync(code: "SR-NOLINE-SUPP").ConfigureAwait(false);
        CreateSupplierReturnRequest request = new()
        {
            SupplierId = supplier.Id,
            Reason = "Damaged batch",
            Lines = []
        };

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be("RETURN_MUST_HAVE_LINES");
        result.StatusCode.Should().Be(422);
    }

    /// <summary>CHG-ENH-007 V7 — per-line stock check: when any line's available stock is below its quantity,
    /// ConfirmAsync MUST short-circuit with INSUFFICIENT_STOCK (with the offending line ID in extensions),
    /// no SupplierReturnCompletedEvent is published, and status stays Draft.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task SupplierReturnService_Confirm_ReturnsInsufficientStock_PerLine()
    {
        // Arrange — multi-line SR: line 1 (product 100 qty 5) OK, line 2 (product 200 qty 20) over-quantity.
        Supplier supplier = await SeedSupplierAsync(code: "SR-CHG007-INSUF").ConfigureAwait(false);
        SupplierReturn sr = new()
        {
            ReturnNumber = $"SR-{DateTime.UtcNow:yyyyMMdd}-CHG7",
            SupplierId = supplier.Id,
            Status = nameof(SupplierReturnStatus.Draft),
            Reason = "Defective batch",
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        };
        sr.Lines.Add(new SupplierReturnLine { ProductId = 100, WarehouseId = 1, Quantity = 5m });
        sr.Lines.Add(new SupplierReturnLine { ProductId = 200, WarehouseId = 1, Quantity = 20m });
        Context.SupplierReturns.Add(sr);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(1, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
            {
                WarehouseId = 1, ProductId = 100, TotalAvailableQuantity = 100m
            }));
        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(1, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
            {
                WarehouseId = 1, ProductId = 200, TotalAvailableQuantity = 3m
            }));
        int offendingLineId = sr.Lines.First(l => l.ProductId == 200).Id;

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.ConfirmAsync(sr.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(CommonErrorCodes.InsufficientStock);
        result.StatusCode.Should().Be(409);
        result.Extensions.Should().NotBeNull();
        IReadOnlyDictionary<string, object?> extensions = result.Extensions!;
        extensions.Should().ContainKey("supplierReturnLineId");
        extensions["supplierReturnLineId"].Should().Be(offendingLineId);
        extensions["productId"].Should().Be(200);
        sr.Status.Should().Be(nameof(SupplierReturnStatus.Draft), "Status MUST stay Draft on validation failure.");
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<SupplierReturnCompletedEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>CHG-ENH-007 B10 / E6 — when IInventoryClient surfaces SERVICE_UNAVAILABLE, ConfirmAsync MUST propagate 503, leave status at Draft, and not publish SupplierReturnCompletedEvent.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task SupplierReturnService_ConfirmAsync_ReturnsServiceUnavailable_WhenInventoryClient503()
    {
        // Arrange
        Supplier supplier = await SeedSupplierAsync(code: "SR-CHG007-503").ConfigureAwait(false);
        SupplierReturn sr = new()
        {
            ReturnNumber = $"SR-{DateTime.UtcNow:yyyyMMdd}-CHG7503",
            SupplierId = supplier.Id,
            Status = nameof(SupplierReturnStatus.Draft),
            Reason = "Defective batch",
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        };
        sr.Lines.Add(new SupplierReturnLine { ProductId = 100, WarehouseId = 1, Quantity = 5m });
        Context.SupplierReturns.Add(sr);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<StockAvailabilityResponse>.Failure(
                CommonErrorCodes.ServiceUnavailable,
                "Downstream service Inventory is unavailable. Please retry shortly.",
                503));

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.ConfirmAsync(sr.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(CommonErrorCodes.ServiceUnavailable);
        result.StatusCode.Should().Be(503);
        sr.Status.Should().Be(nameof(SupplierReturnStatus.Draft), "Status MUST stay Draft when stock validation cannot be performed.");
        sr.ConfirmedAtUtc.Should().BeNull();
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<SupplierReturnCompletedEvent>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>CHG-ENH-007 V7 happy path — when every line has sufficient warehouse-wide stock, confirm succeeds, status flips to Confirmed, and SupplierReturnCompletedEvent is published.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task SupplierReturnService_Confirm_Succeeds_WhenAllLinesHaveStock()
    {
        // Arrange
        Supplier supplier = await SeedSupplierAsync(code: "SR-CHG007-OK").ConfigureAwait(false);
        SupplierReturn sr = new()
        {
            ReturnNumber = $"SR-{DateTime.UtcNow:yyyyMMdd}-CHG7OK",
            SupplierId = supplier.Id,
            Status = nameof(SupplierReturnStatus.Draft),
            Reason = "Defective batch",
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = 1
        };
        sr.Lines.Add(new SupplierReturnLine { ProductId = 100, WarehouseId = 1, Quantity = 5m });
        sr.Lines.Add(new SupplierReturnLine { ProductId = 200, WarehouseId = 1, Quantity = 3m });
        Context.SupplierReturns.Add(sr);
        await Context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

        _mockInventoryClient
            .Setup(c => c.GetAvailableStockAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int whId, int pid, CancellationToken _) => Result<StockAvailabilityResponse>.Success(new StockAvailabilityResponse
            {
                WarehouseId = whId, ProductId = pid, TotalAvailableQuantity = 1000m
            }));

        // Act
        Result<SupplierReturnDetailDto> result = await _sut.ConfirmAsync(sr.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Status.Should().Be(nameof(SupplierReturnStatus.Confirmed));
        _mockPublishEndpoint.Verify(
            x => x.Publish(It.IsAny<SupplierReturnCompletedEvent>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
