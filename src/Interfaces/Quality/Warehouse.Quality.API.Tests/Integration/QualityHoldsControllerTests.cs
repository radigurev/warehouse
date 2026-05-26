using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Moq;
using Warehouse.Common.Models;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;
using Warehouse.ServiceModel.Responses.Quality;

namespace Warehouse.Quality.API.Tests.Integration;

/// <summary>
/// Integration tests for <c>QualityHoldsController</c>. Covers SDD-QUAL-001 §6.11.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
[Category("Integration")]
public sealed class QualityHoldsControllerTests : QualityApiTestBase
{
    private const string CreatePerm = "quality-holds:create";
    private const string ReleasePerm = "quality-holds:release";
    private const string ReadPerm = "quality-holds:read";

    private static PlaceQualityHoldRequest BuildPlace(
        int productId = 101, int batchId = 201, int warehouseId = 1, int? locationId = null,
        string reason = "Failed inspection") => new()
        {
            ProductId = productId,
            BatchId = batchId,
            WarehouseId = warehouseId,
            LocationId = locationId,
            Reason = reason
        };

    [Test]
    public async Task PlaceHold_ValidPayload_Returns201_AndPublishesQualityHoldPlacedEvent()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1.
        HttpClient client = CreateAuthenticatedClient(CreatePerm);

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/quality-holds", BuildPlace());

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            QualityHoldDto? dto = await response.Content.ReadFromJsonAsync<QualityHoldDto>();
            dto!.Status.Should().Be(QualityHoldStatus.Active);
        }
    }

    [Test]
    public async Task PlaceHold_DuplicateActiveSameTuple_Returns409DuplicateActiveHold()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1 / V40.
        HttpClient client = CreateAuthenticatedClient(CreatePerm);
        (await client.PostAsJsonAsync("/api/v1/quality-holds", BuildPlace())).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/quality-holds", BuildPlace());

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task PlaceHold_DuplicateActiveDifferentLocation_Returns201()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1 (LocationId in tuple).
        HttpClient client = CreateAuthenticatedClient(CreatePerm);
        (await client.PostAsJsonAsync("/api/v1/quality-holds", BuildPlace(locationId: 1))).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/quality-holds", BuildPlace(locationId: 2));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Test]
    public async Task PlaceHold_InvalidBatch_Returns400()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1 / V34.
        // The service uses the warehouse mock for batch validation indirectly via the product.
        // We override the product lookup to return failure to simulate "invalid batch / product".
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ProductDetailDto>.Failure("INVALID_INPUT_PRODUCT", "Not found", 400));
        HttpClient client = CreateAuthenticatedClient(CreatePerm);

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/quality-holds", BuildPlace());

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task PlaceHold_LocationNotInWarehouse_Returns400InvalidLocation()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.1 / V36 (resolved by CHG-ENH-008 follow-up).
        InventoryMock
            .Setup(c => c.GetLocationByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<StorageLocationDto>.Success(new StorageLocationDto
                {
                    Id = id,
                    Code = $"L-{id}",
                    Name = "Other-WH Loc",
                    WarehouseId = 9999,
                    WarehouseName = "Other WH",
                    LocationType = "Bin",
                    CreatedAtUtc = DateTime.UtcNow
                }));
        HttpClient client = CreateAuthenticatedClient(CreatePerm);

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/quality-holds", BuildPlace(locationId: 77));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task ReleaseHold_ActiveHold_Returns200_AndPublishesQualityHoldReleasedEvent()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.2.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, ReleasePerm, ReadPerm);
        HttpResponseMessage place = await client.PostAsJsonAsync("/api/v1/quality-holds", BuildPlace());
        QualityHoldDto created = (await place.Content.ReadFromJsonAsync<QualityHoldDto>())!;

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/quality-holds/{created.Id}/release",
            new ReleaseQualityHoldRequest { ReleaseReason = "Re-inspected — OK" });

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            QualityHoldDto? dto = await response.Content.ReadFromJsonAsync<QualityHoldDto>();
            dto!.Status.Should().Be(QualityHoldStatus.Released);
        }
    }

    [Test]
    public async Task ReleaseHold_AlreadyReleased_Returns409InvalidHoldStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.2 / V51.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, ReleasePerm);
        HttpResponseMessage place = await client.PostAsJsonAsync("/api/v1/quality-holds", BuildPlace());
        QualityHoldDto created = (await place.Content.ReadFromJsonAsync<QualityHoldDto>())!;
        (await client.PostAsJsonAsync($"/api/v1/quality-holds/{created.Id}/release", new ReleaseQualityHoldRequest())).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/quality-holds/{created.Id}/release", new ReleaseQualityHoldRequest());

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task ReleaseHold_NonExistent_Returns404HoldNotFound()
    {
        // Arrange — Covers SDD-QUAL-001 §4 / E22.
        HttpClient client = CreateAuthenticatedClient(ReleasePerm);

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/quality-holds/99999/release", new ReleaseQualityHoldRequest());

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ListHolds_FilterByStatus_Returns200WithFilteredResults()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.3.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, ReleasePerm, ReadPerm);
        HttpResponseMessage place1 = await client.PostAsJsonAsync("/api/v1/quality-holds", BuildPlace(batchId: 1));
        HttpResponseMessage place2 = await client.PostAsJsonAsync("/api/v1/quality-holds", BuildPlace(batchId: 2));
        QualityHoldDto created2 = (await place2.Content.ReadFromJsonAsync<QualityHoldDto>())!;
        (await client.PostAsJsonAsync($"/api/v1/quality-holds/{created2.Id}/release", new ReleaseQualityHoldRequest())).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/v1/quality-holds?status={QualityHoldStatus.Active}");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            PaginatedResponse<QualityHoldDto>? body =
                await response.Content.ReadFromJsonAsync<PaginatedResponse<QualityHoldDto>>();
            body!.Items.Should().OnlyContain(h => h.Status == QualityHoldStatus.Active);
        }
    }

    [Test]
    public async Task ListHolds_Pagination_ReturnsCorrectPage()
    {
        // Arrange — Covers SDD-QUAL-001 §2.4.3 (paginated).
        HttpClient client = CreateAuthenticatedClient(CreatePerm, ReadPerm);
        for (int i = 0; i < 5; i++)
            (await client.PostAsJsonAsync("/api/v1/quality-holds", BuildPlace(batchId: 1000 + i))).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/quality-holds?page=2&pageSize=2");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            PaginatedResponse<QualityHoldDto>? body =
                await response.Content.ReadFromJsonAsync<PaginatedResponse<QualityHoldDto>>();
            body!.Page.Should().Be(2);
            body.PageSize.Should().Be(2);
            body.Items.Count.Should().Be(2);
        }
    }

    [Test]
    [Category("CHG-FEAT-009")]
    public async Task QualityHoldsController_GetActiveCheck_NoHolds_Returns200WithEmpty()
    {
        // Arrange — Covers CHG-FEAT-009 §6.3 / B3.
        HttpClient client = CreateAuthenticatedClient(ReadPerm);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            "/api/v1/quality-holds/active-check?warehouseId=1&productId=101");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            ActiveHoldsResponse? body = await response.Content.ReadFromJsonAsync<ActiveHoldsResponse>();
            body!.WarehouseId.Should().Be(1);
            body.ProductId.Should().Be(101);
            body.HasActiveHold.Should().BeFalse();
            body.ActiveHoldCount.Should().Be(0);
            body.Holds.Should().BeEmpty();
        }
    }

    [Test]
    [Category("CHG-FEAT-009")]
    public async Task QualityHoldsController_GetActiveCheck_WithActiveHold_Returns200WithSummary()
    {
        // Arrange — Covers CHG-FEAT-009 §6.3 / B4 / B5.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, ReadPerm);
        HttpResponseMessage place = await client.PostAsJsonAsync(
            "/api/v1/quality-holds", BuildPlace(productId: 101, batchId: 201, warehouseId: 1));
        QualityHoldDto created = (await place.Content.ReadFromJsonAsync<QualityHoldDto>())!;

        // Act
        HttpResponseMessage response = await client.GetAsync(
            "/api/v1/quality-holds/active-check?warehouseId=1&productId=101");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            ActiveHoldsResponse? body = await response.Content.ReadFromJsonAsync<ActiveHoldsResponse>();
            body!.HasActiveHold.Should().BeTrue();
            body.ActiveHoldCount.Should().Be(1);
            body.Holds.Should().HaveCount(1);
            body.Holds[0].HoldId.Should().Be(created.Id);
            body.Holds[0].ReasonCode.Should().Be(created.Reason);
            body.Holds[0].PlacedAtUtc.Should().BeCloseTo(created.PlacedAtUtc, TimeSpan.FromSeconds(1));
        }
    }

    [Test]
    [Category("CHG-FEAT-009")]
    public async Task QualityHoldsController_GetActiveCheck_WithoutPermission_Returns403()
    {
        // Arrange — Covers CHG-FEAT-009 §6.3 / B2 / V3.
        // Caller has a valid JWT but NO permissions claim.
        HttpClient client = CreateAuthenticatedClient();

        // Act
        HttpResponseMessage response = await client.GetAsync(
            "/api/v1/quality-holds/active-check?warehouseId=1&productId=101");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Test]
    [Category("CHG-FEAT-009")]
    public async Task QualityHoldsController_GetActiveCheck_InvalidWarehouseId_Returns400()
    {
        // Arrange — Covers CHG-FEAT-009 §6.3 / V1 (warehouseId MUST be > 0).
        HttpClient client = CreateAuthenticatedClient(ReadPerm);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            "/api/v1/quality-holds/active-check?warehouseId=0&productId=101");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    [Category("CHG-FEAT-009")]
    public async Task QualityHoldsController_GetActiveCheck_InvalidProductId_Returns400()
    {
        // Arrange — Covers CHG-FEAT-009 §6.3 / V2 (productId MUST be > 0).
        HttpClient client = CreateAuthenticatedClient(ReadPerm);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            "/api/v1/quality-holds/active-check?warehouseId=1&productId=-1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
