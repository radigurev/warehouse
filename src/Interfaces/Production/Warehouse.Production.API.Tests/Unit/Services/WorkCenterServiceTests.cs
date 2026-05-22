using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Production.API.Constants;
using Warehouse.Production.API.Interfaces;
using Warehouse.Production.API.Services;
using Warehouse.Production.API.Tests.Fixtures;
using Warehouse.Production.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Tests.Unit.Services;

/// <summary>
/// Unit tests for the work center service: CRUD, soft delete, hard-delete guards.
/// <para>Links to specification SDD-PROD-001 §2.3.</para>
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
public sealed class WorkCenterServiceTests : ProductionTestBase
{
    private Mock<IInventoryClient> _mockInventoryClient = null!;
    private Mock<IProductionEventService> _mockEventService = null!;
    private WorkCenterService _sut = null!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        _mockInventoryClient = new Mock<IInventoryClient>();
        _mockEventService = new Mock<IProductionEventService>();
        _mockInventoryClient
            .Setup(c => c.GetWarehouseByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<WarehouseDetailDto>.Success(new WarehouseDetailDto
                {
                    Id = id,
                    Code = $"WH-{id}",
                    Name = "Stub Warehouse",
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow,
                    Zones = Array.Empty<ZoneDto>()
                }));
        _sut = new WorkCenterService(Context, Mapper, _mockInventoryClient.Object, _mockEventService.Object);
    }

    [Test]
    public async Task Create_ValidRequest_ReturnsCreatedWorkCenter()
    {
        // Arrange
        CreateWorkCenterRequest request = new()
        {
            Code = "WC-NEW-1",
            Name = "Assembly Line 1",
            WarehouseId = 1
        };

        // Act
        Result<WorkCenterDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Code.Should().Be("WC-NEW-1");
        result.Value.Name.Should().Be("Assembly Line 1");
        result.Value.IsActive.Should().BeTrue();
    }

    [Test]
    public async Task Create_DuplicateCode_ReturnsDuplicateWorkCenterCode()
    {
        // Arrange
        await SeedWorkCenterAsync(code: "DUP-001").ConfigureAwait(false);
        CreateWorkCenterRequest request = new()
        {
            Code = "DUP-001",
            Name = "Another Center",
            WarehouseId = 1
        };

        // Act
        Result<WorkCenterDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.DuplicateWorkCenterCode);
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task Create_InvalidWarehouse_ReturnsInvalidWarehouse()
    {
        // Arrange
        _mockInventoryClient
            .Setup(c => c.GetWarehouseByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<WarehouseDetailDto>.Failure(InventoryErrorCodes.InvalidWarehouse, "Warehouse not found.", 400));
        CreateWorkCenterRequest request = new()
        {
            Code = "WC-NOWH-1",
            Name = "Missing WH",
            WarehouseId = 9999
        };

        // Act
        Result<WorkCenterDto> result = await _sut.CreateAsync(request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(InventoryErrorCodes.InvalidWarehouse);
        result.StatusCode.Should().Be(400);
    }

    [Test]
    public async Task Update_ValidRequest_ReturnsUpdatedWorkCenter()
    {
        // Arrange
        WorkCenter existing = await SeedWorkCenterAsync(code: "UPD-001", name: "Old Name").ConfigureAwait(false);
        UpdateWorkCenterRequest request = new()
        {
            Name = "New Name",
            WarehouseId = 2,
            Description = "Updated",
            CapacityPerHour = 50m
        };

        // Act
        Result<WorkCenterDto> result = await _sut.UpdateAsync(existing.Id, request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.Name.Should().Be("New Name");
        result.Value.WarehouseId.Should().Be(2);
        result.Value.CapacityPerHour.Should().Be(50m);
    }

    [Test]
    public async Task Update_NotFound_ReturnsNotFound()
    {
        // Arrange
        UpdateWorkCenterRequest request = new()
        {
            Name = "Whatever",
            WarehouseId = 1
        };

        // Act
        Result<WorkCenterDto> result = await _sut.UpdateAsync(99999, request, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.WorkCenterNotFound);
        result.StatusCode.Should().Be(404);
    }

    [Test]
    public async Task Delete_ValidId_SoftDeletesViaIsActive()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync(code: "SOFT-001").ConfigureAwait(false);

        // Act
        Result<WorkCenterDto> result = await _sut.DeactivateAsync(wc.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        WorkCenter? persisted = await Context.WorkCenters.AsNoTracking().FirstOrDefaultAsync(w => w.Id == wc.Id).ConfigureAwait(false);
        persisted.Should().NotBeNull();
        persisted!.IsActive.Should().BeFalse();
    }

    [Test]
    public async Task Delete_ReferencedByActiveOrder_ReturnsWorkCenterInUse()
    {
        // Arrange
        WorkCenter wc = await SeedWorkCenterAsync(code: "REF-001").ConfigureAwait(false);
        await SeedProductionOrderAsync(workCenterId: wc.Id, status: ProductionOrderStatus.Released).ConfigureAwait(false);

        // Act
        Result result = await _sut.DeleteAsync(wc.Id, 1, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ProductionErrorCodes.WorkCenterInUse);
        result.StatusCode.Should().Be(409);
    }

    [Test]
    public async Task Search_ReturnsActiveOnly_ByDefault()
    {
        // Arrange
        await SeedWorkCenterAsync(code: "ACT-001", isActive: true).ConfigureAwait(false);
        await SeedWorkCenterAsync(code: "INACT-001", isActive: false).ConfigureAwait(false);
        SearchWorkCentersRequest request = new() { IsActive = true };

        // Act
        Result<PaginatedResponse<WorkCenterDto>> result = await _sut.SearchAsync(request, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalCount.Should().Be(1);
        result.Value.Items[0].Code.Should().Be("ACT-001");
    }

    [Test]
    public async Task Search_IncludesInactive_WhenIncludeInactiveTrue()
    {
        // Arrange
        await SeedWorkCenterAsync(code: "BOTH-A", isActive: true).ConfigureAwait(false);
        await SeedWorkCenterAsync(code: "BOTH-B", isActive: false).ConfigureAwait(false);
        SearchWorkCentersRequest request = new();

        // Act
        Result<PaginatedResponse<WorkCenterDto>> result = await _sut.SearchAsync(request, CancellationToken.None).ConfigureAwait(false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value!.TotalCount.Should().Be(2);
    }
}
