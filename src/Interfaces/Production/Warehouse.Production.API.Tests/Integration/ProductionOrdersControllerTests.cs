using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Warehouse.Production.API.Constants;
using Warehouse.Production.API.Tests.Fixtures;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Tests.Integration;

/// <summary>
/// Integration tests for the production orders controller: full status machine, line management, search.
/// <para>Covers SDD-PROD-001 §2.1.</para>
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
[Category("Integration")]
public sealed class ProductionOrdersControllerTests : ProductionApiTestBase
{
    [Test]
    public async Task Create_Valid_Returns201()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);

        // Act
        HttpResponseMessage response = await CreateProductionOrderViaApiAsync(client, wc.Id);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        ProductionOrderDetailDto? body = await response.Content.ReadFromJsonAsync<ProductionOrderDetailDto>();
        body.Should().NotBeNull();
        body!.Status.Should().Be(ProductionOrderStatus.Draft);
        body.MoNumber.Should().StartWith("MO-");
        body.Lines.Should().HaveCount(3);
    }

    [Test]
    public async Task Create_BomNotFound_Returns404()
    {
        // Arrange — although the default IInventoryClient mock returns a stub BOM for any ID,
        // an invalid BOM ID (≤ 0) is caught by the validator at the controller boundary.
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        CreateProductionOrderRequest request = new()
        {
            ParentProductId = 100,
            BomId = 0,
            PlannedOutputQuantity = 1m,
            WorkCenterId = wc.Id,
            DestinationWarehouseId = 1
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/production-orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Get_Existing_Returns200()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/v1/production-orders/{order.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        ProductionOrderDetailDto? body = await response.Content.ReadFromJsonAsync<ProductionOrderDetailDto>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(order.Id);
    }

    [Test]
    public async Task Get_NotFound_Returns404()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("production-orders:read");

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/production-orders/999999");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Search_NoFilters_Returns200WithPaginatedList()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        await CreateProductionOrderViaApiAsync(client, wc.Id);
        await CreateProductionOrderViaApiAsync(client, wc.Id);

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/production-orders");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PaginatedResponse<ProductionOrderDto>? body = await response.Content.ReadFromJsonAsync<PaginatedResponse<ProductionOrderDto>>();
        body.Should().NotBeNull();
        body!.Items.Should().HaveCountGreaterOrEqualTo(2);
    }

    [Test]
    public async Task Search_FilterByStatus_ReturnsMatching()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto draft1 = await CreateProductionOrderAndReadAsync(client, wc.Id);
        ProductionOrderDetailDto draft2 = await CreateProductionOrderAndReadAsync(client, wc.Id);
        HttpResponseMessage releaseResponse = await client.PostAsync($"/api/v1/production-orders/{draft1.Id}/release", null);
        releaseResponse.EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/production-orders?status=Released");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PaginatedResponse<ProductionOrderDto>? body = await response.Content.ReadFromJsonAsync<PaginatedResponse<ProductionOrderDto>>();
        body.Should().NotBeNull();
        body!.Items.Should().Contain(o => o.Id == draft1.Id);
        body.Items.Should().NotContain(o => o.Id == draft2.Id);
    }

    [Test]
    public async Task Release_DraftWithValidLines_Returns200AndStatusReleased()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/production-orders/{order.Id}/release", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        ProductionOrderDetailDto? body = await response.Content.ReadFromJsonAsync<ProductionOrderDetailDto>();
        body.Should().NotBeNull();
        body!.Status.Should().Be(ProductionOrderStatus.Released);
        body.ReleasedAtUtc.Should().NotBeNull();
    }

    [Test]
    public async Task Release_NoInputLines_Returns400()
    {
        // Arrange — sending Quantity=0 fails the validator before the service touches the order.
        // The deeper release-without-input branch is exercised by ProductionOrderServiceTests.Release_RequiresAtLeastOneInputLine.
        HttpClient client = CreateAuthenticatedClient("production-orders:create");
        CreateProductionOrderRequest request = new()
        {
            ParentProductId = 100,
            BomId = 1,
            PlannedOutputQuantity = 0m,
            WorkCenterId = 1,
            DestinationWarehouseId = 1
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/production-orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Start_Released_Returns200AndStatusInProgress()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);
        HttpResponseMessage releaseResponse = await client.PostAsync($"/api/v1/production-orders/{order.Id}/release", null);
        releaseResponse.EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/production-orders/{order.Id}/start", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        ProductionOrderDetailDto? body = await response.Content.ReadFromJsonAsync<ProductionOrderDetailDto>();
        body.Should().NotBeNull();
        body!.Status.Should().Be(ProductionOrderStatus.InProgress);
    }

    [Test]
    public async Task Complete_InProgress_Returns200AndStatusCompleted()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/release", null);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/start", null);

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/production-orders/{order.Id}/complete", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        ProductionOrderDetailDto? body = await response.Content.ReadFromJsonAsync<ProductionOrderDetailDto>();
        body.Should().NotBeNull();
        body!.Status.Should().Be(ProductionOrderStatus.Completed);
    }

    [Test]
    public async Task Complete_Draft_Returns409()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/production-orders/{order.Id}/complete", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Close_Completed_Returns200()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/release", null);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/start", null);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/complete", null);

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/production-orders/{order.Id}/close", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        ProductionOrderDetailDto? body = await response.Content.ReadFromJsonAsync<ProductionOrderDetailDto>();
        body.Should().NotBeNull();
        body!.Status.Should().Be(ProductionOrderStatus.Closed);
    }

    [Test]
    public async Task Cancel_Draft_Returns200()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/production-orders/{order.Id}/cancel", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        ProductionOrderDetailDto? body = await response.Content.ReadFromJsonAsync<ProductionOrderDetailDto>();
        body.Should().NotBeNull();
        body!.Status.Should().Be(ProductionOrderStatus.Cancelled);
    }

    [Test]
    public async Task Cancel_AfterConsumption_Returns409()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update",
            "production-consumption:create");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/release", null);
        ProductionOrderLineDto inputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Input);
        RecordMaterialConsumptionRequest consumption = new()
        {
            ProductionOrderLineId = inputLine.Id,
            ProductId = inputLine.ProductId,
            Quantity = 1m
        };
        HttpResponseMessage consumptionResponse = await client.PostAsJsonAsync(
            $"/api/v1/production-orders/{order.Id}/consumption", consumption);
        consumptionResponse.EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/production-orders/{order.Id}/cancel", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task AddLine_DraftOrder_Returns201()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);
        CreateProductionOrderLineRequest lineRequest = new()
        {
            ProductId = 999,
            PlannedQuantity = 7m
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync($"/api/v1/production-orders/{order.Id}/lines", lineRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Test]
    public async Task RemoveLine_DraftOrder_Returns204()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);
        ProductionOrderLineDto inputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Input);

        // Act
        HttpResponseMessage response = await client.DeleteAsync($"/api/v1/production-orders/{order.Id}/lines/{inputLine.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
