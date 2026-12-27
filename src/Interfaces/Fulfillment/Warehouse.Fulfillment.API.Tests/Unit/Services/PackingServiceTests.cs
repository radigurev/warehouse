using Microsoft.EntityFrameworkCore;
using Moq;
using Warehouse.Common.Enums;
using Warehouse.Common.Models;
using Warehouse.Fulfillment.API.Interfaces;
using Warehouse.Fulfillment.API.Services;
using Warehouse.Fulfillment.API.Tests.Fixtures;
using Warehouse.Fulfillment.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Fulfillment;
using Warehouse.ServiceModel.Requests.Fulfillment;

namespace Warehouse.Fulfillment.API.Tests.Unit.Services;

/// <summary>
/// Tests for <see cref="PackingService"/> covering parcel CRUD, item management, and packing completion.
/// <para>Linked to SDD-FULF-001 section 2.3.</para>
/// </summary>
[TestFixture]
[Category("SDD-FULF-001")]
public sealed class PackingServiceTests : FulfillmentTestBase
{
    private Mock<IFulfillmentEventService> _mockEventService = null!;
    private Mock<IFulfillmentLookupResolver> _mockLookupResolver = null!;
    private PackingService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockEventService = new Mock<IFulfillmentEventService>();
        _mockLookupResolver = new Mock<IFulfillmentLookupResolver>();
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
        _sut = new PackingService(Context, Mapper, _mockEventService.Object, _mockLookupResolver.Object);
    }

    [Test]
    public async Task CreateParcelAsync_PickingSO_ReturnsCreatedParcel()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        await SeedPickListAsync(so.Id, so.Lines.First().Id, status: nameof(PickListStatus.Completed));
        CreateParcelRequest request = new() { Weight = 2.5m, Notes = "Fragile" };

        // Act
        Result<ParcelDto> result = await _sut.CreateParcelAsync(so.Id, request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.ParcelNumber, Does.StartWith("PKG-"));
            Assert.That(result.Value.WeightKg, Is.EqualTo(2.5m));
        });
    }

    [Test]
    public async Task CreateParcelAsync_GeneratesParcelNumber()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        await SeedPickListAsync(so.Id, so.Lines.First().Id, status: nameof(PickListStatus.Completed));
        CreateParcelRequest request = new();

        // Act
        Result<ParcelDto> result = await _sut.CreateParcelAsync(so.Id, request, 1, CancellationToken.None);

        // Assert
        Assert.That(result.Value!.ParcelNumber, Does.Match(@"PKG-\d{8}-\d{4}"));
    }

    [Test]
    public async Task CreateParcelAsync_DraftSO_ReturnsConflictError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Draft));
        CreateParcelRequest request = new();

        // Act
        Result<ParcelDto> result = await _sut.CreateParcelAsync(so.Id, request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("SO_NOT_PACKABLE"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task CreateParcelAsync_PickingSOWithNoCompletedPicks_ReturnsConflictError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        CreateParcelRequest request = new();

        // Act
        Result<ParcelDto> result = await _sut.CreateParcelAsync(so.Id, request, 1, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("SO_NOT_PACKABLE"));
        });
    }

    [Test]
    public async Task CreateParcelAsync_NonExistentSO_ReturnsNotFound()
    {
        // Arrange
        CreateParcelRequest request = new();

        // Act
        Result<ParcelDto> result = await _sut.CreateParcelAsync(999, request, 1, CancellationToken.None);

        // Assert
        Assert.That(result.ErrorCode, Is.EqualTo("SO_NOT_FOUND"));
    }

    [Test]
    public async Task AddItemAsync_ValidRequest_ReturnsCreatedItem()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m, status: nameof(PickListStatus.Completed));
        Parcel parcel = await SeedParcelAsync(so.Id);
        int pickLineId = pl.Lines.First().Id;
        AddParcelItemRequest request = new() { ProductId = 100, Quantity = 5m, PickListLineId = pickLineId };

        // Act
        Result<ParcelItemDto> result = await _sut.AddItemAsync(so.Id, parcel.Id, request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.ProductId, Is.EqualTo(100));
            Assert.That(result.Value.Quantity, Is.EqualTo(5m));
        });
    }

    [Test]
    public async Task AddItemAsync_OverPack_ReturnsConflictError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking), orderedQuantity: 10m);
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m, status: nameof(PickListStatus.Completed));
        Parcel parcel = await SeedParcelAsync(so.Id);
        int pickLineId = pl.Lines.First().Id;
        AddParcelItemRequest request = new() { ProductId = 100, Quantity = 15m, PickListLineId = pickLineId };

        // Act
        Result<ParcelItemDto> result = await _sut.AddItemAsync(so.Id, parcel.Id, request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("OVER_PACK"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task AddItemAsync_UnpickedLine_ReturnsError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m, status: nameof(PickListStatus.Pending));
        await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m, status: nameof(PickListStatus.Completed));
        Parcel parcel = await SeedParcelAsync(so.Id);
        int unpickedLineId = pl.Lines.First().Id;
        AddParcelItemRequest request = new() { ProductId = 100, Quantity = 5m, PickListLineId = unpickedLineId };

        // Act
        Result<ParcelItemDto> result = await _sut.AddItemAsync(so.Id, parcel.Id, request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("INVALID_PICK_LINE"));
        });
    }

    [Test]
    public async Task UpdateParcelAsync_ValidRequest_ReturnsUpdatedParcel()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        await SeedPickListAsync(so.Id, so.Lines.First().Id, status: nameof(PickListStatus.Completed));
        Parcel parcel = await SeedParcelAsync(so.Id, weight: 2.0m);
        UpdateParcelRequest request = new() { Weight = 5.0m, TrackingNumber = "TRK-001" };

        // Act
        Result<ParcelDto> result = await _sut.UpdateParcelAsync(so.Id, parcel.Id, request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.WeightKg, Is.EqualTo(5.0m));
        });
    }

    [Test]
    public async Task UpdateParcelAsync_ShippedSO_ReturnsConflictError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Shipped));
        Parcel parcel = await SeedParcelAsync(so.Id);
        UpdateParcelRequest request = new() { Weight = 5.0m };

        // Act
        Result<ParcelDto> result = await _sut.UpdateParcelAsync(so.Id, parcel.Id, request, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("PARCEL_NOT_EDITABLE"));
            Assert.That(result.StatusCode, Is.EqualTo(409));
        });
    }

    [Test]
    public async Task RemoveParcelAsync_ValidRequest_RemovesSuccessfully()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        Parcel parcel = await SeedParcelAsync(so.Id);

        // Act
        Result result = await _sut.RemoveParcelAsync(so.Id, parcel.Id, CancellationToken.None);

        // Assert
        Assert.That(result.IsSuccess, Is.True);
    }

    [Test]
    public async Task RemoveParcelAsync_ShippedSO_ReturnsConflictError()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Shipped));
        Parcel parcel = await SeedParcelAsync(so.Id);

        // Act
        Result result = await _sut.RemoveParcelAsync(so.Id, parcel.Id, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo("PARCEL_NOT_EDITABLE"));
        });
    }

    [Test]
    public async Task RemoveItemAsync_ValidRequest_RemovesSuccessfully()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m, status: nameof(PickListStatus.Completed));
        Parcel parcel = await SeedParcelAsync(so.Id);
        ParcelItem item = await SeedParcelItemAsync(parcel.Id, pl.Lines.First().Id, productId: 100, quantity: 5m);

        // Act
        Result result = await _sut.RemoveItemAsync(so.Id, parcel.Id, item.Id, CancellationToken.None);

        // Assert
        Assert.That(result.IsSuccess, Is.True);
    }

    [Test]
    public async Task RemoveItemAsync_PackedSO_ReturnsSOToPicking()
    {
        // Arrange
        ParcelItem item = await SeedPackedOrderAsync(nameof(SalesOrderStatus.Packed));

        // Act
        await _sut.RemoveItemAsync(item.Parcel.SalesOrderId, item.ParcelId, item.Id, CancellationToken.None);

        // Assert
        SalesOrder so = await Context.SalesOrders.AsNoTracking().SingleAsync(CancellationToken.None);
        Assert.That(so.Status, Is.EqualTo(nameof(SalesOrderStatus.Picking)));
    }

    [TestCase(false, nameof(SalesOrderStatus.Picking))]
    [TestCase(true, nameof(SalesOrderStatus.Packed))]
    public async Task RemoveParcelAsync_PackedSO_StatusFollowsRemainingContent(bool isEmptyParcel, string expectedStatus)
    {
        // Arrange
        ParcelItem item = await SeedPackedOrderAsync(nameof(SalesOrderStatus.Packed));
        int soId = item.Parcel.SalesOrderId;
        int parcelId = isEmptyParcel ? (await SeedParcelAsync(soId)).Id : item.ParcelId;

        // Act
        await _sut.RemoveParcelAsync(soId, parcelId, CancellationToken.None);

        // Assert
        SalesOrder so = await Context.SalesOrders.AsNoTracking().SingleAsync(CancellationToken.None);
        Assert.That(so.Status, Is.EqualTo(expectedStatus));
    }

    [TestCase(nameof(SalesOrderStatus.Shipped))]
    [TestCase(nameof(SalesOrderStatus.Completed))]
    public async Task AddAndRemoveItemAsync_DispatchedSO_ReturnConflictError(string status)
    {
        // Arrange
        ParcelItem item = await SeedPackedOrderAsync(status);
        int soId = item.Parcel.SalesOrderId;
        AddParcelItemRequest request = new() { ProductId = item.ProductId, Quantity = 1m, PickListLineId = item.PickListLineId };

        // Act
        Result<ParcelItemDto> added = await _sut.AddItemAsync(soId, item.ParcelId, request, CancellationToken.None);
        Result removed = await _sut.RemoveItemAsync(soId, item.ParcelId, item.Id, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That((added.StatusCode, added.ErrorCode), Is.EqualTo(((int?)409, "PARCEL_NOT_EDITABLE")));
            Assert.That((removed.StatusCode, removed.ErrorCode), Is.EqualTo(((int?)409, "PARCEL_NOT_EDITABLE")));
        });
    }

    [Test]
    public async Task ListParcelsAsync_ExistingSO_ReturnsParcelsWithItems()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        await SeedParcelAsync(so.Id);
        await SeedParcelAsync(so.Id, weight: 3.0m);

        // Act
        Result<IReadOnlyList<ParcelDto>> result = await _sut.ListParcelsAsync(so.Id, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public async Task PackingCompletion_AllLinesPacked_TransitionsSOToPacked()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking), orderedQuantity: 10m);
        PickList pl = await SeedPickListAsync(so.Id, so.Lines.First().Id, requestedQuantity: 10m, status: nameof(PickListStatus.Completed));
        Parcel parcel = await SeedParcelAsync(so.Id);
        int pickLineId = pl.Lines.First().Id;
        AddParcelItemRequest request = new() { ProductId = 100, Quantity = 10m, PickListLineId = pickLineId };

        // Act
        await _sut.AddItemAsync(so.Id, parcel.Id, request, CancellationToken.None);

        // Assert
        await Context.Entry(so).ReloadAsync(CancellationToken.None);
        Assert.That(so.Status, Is.EqualTo(nameof(SalesOrderStatus.Packed)));
    }

    [Test]
    public async Task GetParcelByIdAsync_ExistingParcel_ReturnsParcel()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));
        Parcel parcel = await SeedParcelAsync(so.Id);

        // Act
        Result<ParcelDto> result = await _sut.GetParcelByIdAsync(so.Id, parcel.Id, CancellationToken.None);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value!.Id, Is.EqualTo(parcel.Id));
        });
    }

    [Test]
    public async Task GetParcelByIdAsync_NonExistentParcel_ReturnsNotFound()
    {
        // Arrange
        SalesOrder so = await SeedSalesOrderAsync(status: nameof(SalesOrderStatus.Picking));

        // Act
        Result<ParcelDto> result = await _sut.GetParcelByIdAsync(so.Id, 999, CancellationToken.None);

        // Assert
        Assert.That(result.ErrorCode, Is.EqualTo("PARCEL_NOT_FOUND"));
    }

    /// <summary>
    /// Seeds an order for 10 pieces, packed as 6 and 4 in two parcels, and returns the item with 4.
    /// </summary>
    private async Task<ParcelItem> SeedPackedOrderAsync(string status)
    {
        SalesOrder so = await SeedSalesOrderAsync(status, orderedQuantity: 10m);
        SalesOrderLine line = so.Lines.First();
        line.PackedQuantity = 10m;
        PickList pickList = await SeedPickListAsync(so.Id, line.Id, requestedQuantity: 10m, status: nameof(PickListStatus.Completed));
        int pickLineId = pickList.Lines.First().Id;
        Parcel first = await SeedParcelAsync(so.Id);
        Parcel second = await SeedParcelAsync(so.Id);
        await SeedParcelItemAsync(first.Id, pickLineId, quantity: 6m);
        ParcelItem item = await SeedParcelItemAsync(second.Id, pickLineId, quantity: 4m);
        Context.ChangeTracker.Clear();
        return item;
    }
}
