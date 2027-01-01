using MassTransit;
using Microsoft.EntityFrameworkCore;
using Moq;
using Warehouse.Common.Enums;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Fulfillment.API.Interfaces;
using Warehouse.Fulfillment.API.Services;
using Warehouse.Fulfillment.API.Tests.Fixtures;
using Warehouse.Fulfillment.DBModel.Models;
using Warehouse.Correlation;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Customers;
using Warehouse.ServiceModel.DTOs.Fulfillment;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Fulfillment;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Fulfillment.API.Tests.Unit.Services;

/// <summary>
/// Tests for <see cref="CustomerReturnService"/> covering create, status transitions, event publishing.
/// <para>Linked to SDD-FULF-001 section 2.7.</para>
/// </summary>
[TestFixture]
[Category("SDD-FULF-001")]
public sealed class CustomerReturnServiceTests : FulfillmentTestBase
{
    private Mock<IPublishEndpoint> _mockPublishEndpoint = null!;
    private Mock<ICorrelationIdAccessor> _mockCorrelationIdAccessor = null!;
    private Mock<IFulfillmentEventService> _mockEventService = null!;
    private Mock<IFulfillmentLookupResolver> _mockLookupResolver = null!;
    private Mock<ICustomerClient> _mockCustomerClient = null!;
    private CustomerReturnService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockPublishEndpoint = new Mock<IPublishEndpoint>();
        _mockCorrelationIdAccessor = new Mock<ICorrelationIdAccessor>();
        _mockEventService = new Mock<IFulfillmentEventService>();
        _mockLookupResolver = new Mock<IFulfillmentLookupResolver>();
        _mockCustomerClient = new Mock<ICustomerClient>();

        _mockCustomerClient
            .Setup(c => c.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) => Result<CustomerDetailDto>.Success(new CustomerDetailDto
            {
                Id = id, Code = $"C{id}", Name = $"Customer {id}", IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                Addresses = [], Phones = [], Emails = [], Accounts = []
            }));

        _mockLookupResolver
            .Setup(r => r.ResolveCustomerNameAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);
        _mockLookupResolver
            .Setup(r => r.ResolveCustomerNamesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, string>());
        _mockLookupResolver
            .Setup(r => r.ResolveWarehouseNameAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);
        _mockLookupResolver
            .Setup(r => r.ResolveWarehouseNamesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, string>());
        _mockLookupResolver
            .Setup(r => r.ResolveProductsAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, (string Code, string Name)>());
        _mockLookupResolver
            .Setup(r => r.ResolveStorageLocationCodesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<int, string>());

        _sut = new CustomerReturnService(Context, Mapper, _mockPublishEndpoint.Object, _mockCorrelationIdAccessor.Object, _mockEventService.Object, _mockLookupResolver.Object, _mockCustomerClient.Object);
    }

    [Test]
    public async Task CreateAsync_ValidRequest_ReturnsCreatedReturn()
    {
        // Arrange
        CreateCustomerReturnRequest request = new()
        {
            CustomerId = 1, Reason = "Defective product",
            Lines = [new CreateCustomerReturnLineRequest { ProductId = 100, WarehouseId = 1, Quantity = 5 }]
        };

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.ReturnNumber, Does.StartWith("RMA-"));
            Assert.That(result.Value.Status, Is.EqualTo(nameof(CustomerReturnStatus.Draft)));
            Assert.That(result.Value.Lines, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task CreateAsync_WithSalesOrderId_AssociatesSOReference()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync();
        CreateCustomerReturnRequest request = new()
        {
            CustomerId = 1, SalesOrderId = so.Id, Reason = "Wrong item",
            Lines = [new CreateCustomerReturnLineRequest { ProductId = 100, WarehouseId = 1, Quantity = 3 }]
        };

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.SalesOrderId, Is.EqualTo(so.Id));
        });
    }

    [Test]
    public async Task CreateAsync_RecordsEvent()
    {
        // Arrange
        CreateCustomerReturnRequest request = new()
        {
            CustomerId = 1, Reason = "Broken",
            Lines = [new CreateCustomerReturnLineRequest { ProductId = 100, WarehouseId = 1, Quantity = 2 }]
        };

        // Act
        await _sut.CreateAsync(request, 1, CancellationToken.None);

        // Assert
        _mockEventService.Verify(
            e => e.RecordEventAsync("CustomerReturnCreated", "CustomerReturn", It.IsAny<int>(), 1, null, CancellationToken.None, null, null),
            Times.Once);
    }

    [Test]
    public async Task GetByIdAsync_NonExistentId_ReturnsNotFound()
    {
        // Arrange
        int nonExistentId = 999;

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.GetByIdAsync(nonExistentId, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("RETURN_NOT_FOUND"));
            Assert.That(result.StatusCode, Is.EqualTo(404));
        });
    }

    [Test]
    public async Task ConfirmAsync_DraftReturn_TransitionsToConfirmed()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Draft));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.ConfirmAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Status, Is.EqualTo(nameof(CustomerReturnStatus.Confirmed)));
        });
    }

    [Test]
    public async Task ConfirmAsync_DraftReturn_RecordsConfirmationTimestamp()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Draft));

        // Act
        await _sut.ConfirmAsync(cr.Id, 42, CancellationToken.None);

        // Assert
        await Context.Entry(cr).ReloadAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(cr.ConfirmedAtUtc, Is.Not.Null);
            Assert.That(cr.ConfirmedByUserId, Is.EqualTo(42));
        });
    }

    [Test]
    public async Task ConfirmAsync_AlreadyConfirmed_ReturnsConflictError()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Confirmed));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.ConfirmAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("RETURN_ALREADY_CONFIRMED"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task ConfirmAsync_ReturnWithNoLines_ReturnsError()
    {
        // Arrange
        CustomerReturn cr = await SeedEmptyCustomerReturnAsync(status: nameof(CustomerReturnStatus.Draft));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.ConfirmAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("RETURN_MUST_HAVE_LINES"));
        });
    }

    [Test]
    public async Task ConfirmAsync_NonDraftReturn_ReturnsConflictError()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Received));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.ConfirmAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("INVALID_RETURN_STATUS_TRANSITION"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task ReceiveAsync_ConfirmedReturn_TransitionsToReceived()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Confirmed));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.ReceiveAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Status, Is.EqualTo(nameof(CustomerReturnStatus.Received)));
        });
    }

    [Test]
    public async Task ReceiveAsync_ConfirmedReturn_PublishesCustomerReturnReceivedEvent()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Confirmed));

        // Act
        await _sut.ReceiveAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        _mockPublishEndpoint.Verify(
            x => x.Publish(
                It.Is<CustomerReturnReceivedEvent>(e =>
                    e.CurrencyCode == null
                    && e.ShipmentId == null
                    && e.Lines.Single().UnitPrice == null),
                CancellationToken.None),
            Times.Once);
    }

    [Test]
    public async Task ReceiveAsync_ReturnWithOrder_PublishesPriceCurrencyAndShipment()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Shipped), productId: 100, unitPrice: 25m);
        Shipment shipment = await SeedShipmentAsync(so.Id);
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Confirmed), salesOrderId: so.Id, productId: 100);
        cr.Lines.Add(new CustomerReturnLine { ProductId = 200, WarehouseId = 1, Quantity = 1m });
        await Context.SaveChangesAsync(CancellationToken.None);

        // Act
        await _sut.ReceiveAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        _mockPublishEndpoint.Verify(
            x => x.Publish(
                It.Is<CustomerReturnReceivedEvent>(e =>
                    e.CurrencyCode == so.CurrencyCode
                    && e.ShipmentId == shipment.Id
                    && e.Lines.Single(l => l.ProductId == 100).UnitPrice == 25m
                    && e.Lines.Single(l => l.ProductId == 200).UnitPrice == null),
                CancellationToken.None),
            Times.Once);
    }

    [Test]
    public async Task ReceiveAsync_NonConfirmedReturn_ReturnsConflictError()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Draft));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.ReceiveAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("RETURN_NOT_RECEIVABLE"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task ReceiveAsync_AlreadyReceived_ReturnsConflictError()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Received));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.ReceiveAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("RETURN_ALREADY_RECEIVED"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task CloseAsync_ReceivedReturn_TransitionsToClosed()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Received));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.CloseAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Status, Is.EqualTo(nameof(CustomerReturnStatus.Closed)));
        });
    }

    [Test]
    public async Task CloseAsync_NonReceivedReturn_ReturnsConflictError()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Confirmed));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.CloseAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("RETURN_NOT_CLOSEABLE"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task CancelAsync_DraftReturn_TransitionsToCancelled()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Draft));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.CancelAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Status, Is.EqualTo(nameof(CustomerReturnStatus.Cancelled)));
        });
    }

    [Test]
    public async Task CancelAsync_ConfirmedReturn_TransitionsToCancelled()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Confirmed));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.CancelAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.That(result.Value!.Status, Is.EqualTo(nameof(CustomerReturnStatus.Cancelled)));
    }

    [Test]
    public async Task CancelAsync_ReceivedReturn_ReturnsConflictError()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Received));

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.CancelAsync(cr.Id, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("INVALID_RETURN_STATUS_TRANSITION"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task SearchAsync_ByCustomerId_ReturnsFilteredResults()
    {
        // Arrange
        await SeedCustomerReturnAsync(customerId: 1);
        await SeedCustomerReturnAsync(customerId: 2);
        SearchCustomerReturnsRequest request = new() { CustomerId = 1, Page = 1, PageSize = 10 };

        // Act
        Result<PaginatedResponse<CustomerReturnDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        Assert.That(result.Value!.TotalCount, Is.EqualTo(1));
    }

    [Test]
    public async Task SearchAsync_ByStatus_ReturnsFilteredResults()
    {
        // Arrange
        await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Draft));
        await SeedCustomerReturnAsync(status: nameof(CustomerReturnStatus.Confirmed));
        SearchCustomerReturnsRequest request = new() { Status = nameof(CustomerReturnStatus.Draft), Page = 1, PageSize = 10 };

        // Act
        Result<PaginatedResponse<CustomerReturnDto>> result = await _sut.SearchAsync(request, CancellationToken.None);

        // Assert
        Assert.That(result.Value!.TotalCount, Is.EqualTo(1));
    }

    [Test]
    public async Task GetByIdAsync_ExistingReturn_ReturnsReturnWithLines()
    {
        // Arrange
        CustomerReturn cr = await SeedCustomerReturnAsync(customerId: 1, productId: 100, quantity: 5m);

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.GetByIdAsync(cr.Id, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Id, Is.EqualTo(cr.Id));
            Assert.That(result.Value.ReturnNumber, Is.EqualTo(cr.ReturnNumber));
            Assert.That(result.Value.Lines, Has.Count.EqualTo(1));
        });
    }

    /// <summary>CHG-ENH-007 V6 — CreateAsync MUST short-circuit with CUSTOMER_NOT_FOUND when Customers.API returns 404, and persist nothing.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task CustomerReturnService_Create_ReturnsCustomerNotFound_WhenCustomerClient404()
    {
        // Arrange
        _mockCustomerClient
            .Setup(c => c.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<CustomerDetailDto>.Failure(
                CustomerErrorCodes.CustomerNotFound, "Customer 99 not found.", 404));
        CreateCustomerReturnRequest request = new()
        {
            CustomerId = 99, Reason = "Defective",
            Lines = [new CreateCustomerReturnLineRequest { ProductId = 100, WarehouseId = 1, Quantity = 2m }]
        };
        int returnCountBefore = await Context.CustomerReturns.CountAsync(CancellationToken.None);

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None);

        // Assert
        int returnCountAfter = await Context.CustomerReturns.CountAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CustomerErrorCodes.CustomerNotFound));
            Assert.That(result.StatusCode, Is.EqualTo(404));
            Assert.That(returnCountAfter, Is.EqualTo(returnCountBefore), "No CustomerReturn MUST be persisted on validation failure.");
        });
    }

    /// <summary>CHG-ENH-007 B10 / E6 — when Customers.API surfaces SERVICE_UNAVAILABLE, CreateAsync MUST propagate 503 and persist no CustomerReturn.</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task CustomerReturnService_CreateAsync_ReturnsServiceUnavailable_WhenCustomerClient503()
    {
        // Arrange
        _mockCustomerClient
            .Setup(c => c.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<CustomerDetailDto>.Failure(
                CommonErrorCodes.ServiceUnavailable,
                "Downstream service Customers is unavailable. Please retry shortly.",
                503));
        CreateCustomerReturnRequest request = new()
        {
            CustomerId = 1, Reason = "Defective",
            Lines = [new CreateCustomerReturnLineRequest { ProductId = 100, WarehouseId = 1, Quantity = 2m }]
        };
        int returnCountBefore = await Context.CustomerReturns.CountAsync(CancellationToken.None);

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None);

        // Assert
        int returnCountAfter = await Context.CustomerReturns.CountAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(CommonErrorCodes.ServiceUnavailable));
            Assert.That(result.StatusCode, Is.EqualTo(503));
            Assert.That(returnCountAfter, Is.EqualTo(returnCountBefore), "No CustomerReturn MUST be persisted on downstream failure.");
        });
    }

    /// <summary>CHG-ENH-007 V6 — returns intentionally allow inactive customers (the inactive check applies to new SOs, not to RMAs).</summary>
    [Test]
    [Category("CHG-ENH-007")]
    public async Task CustomerReturnService_Create_AllowsInactiveCustomer()
    {
        // Arrange
        _mockCustomerClient
            .Setup(c => c.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) => Result<CustomerDetailDto>.Success(new CustomerDetailDto
            {
                Id = id, Code = $"C{id}", Name = $"Customer {id}", IsActive = false,
                CreatedAtUtc = DateTime.UtcNow,
                Addresses = [], Phones = [], Emails = [], Accounts = []
            }));
        CreateCustomerReturnRequest request = new()
        {
            CustomerId = 1, Reason = "Defective on inactive account",
            Lines = [new CreateCustomerReturnLineRequest { ProductId = 100, WarehouseId = 1, Quantity = 2m }]
        };

        // Act
        Result<CustomerReturnDetailDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Status, Is.EqualTo(nameof(CustomerReturnStatus.Draft)));
            Assert.That(result.Value.ReturnNumber, Does.StartWith("RMA-"));
        });
    }
}
