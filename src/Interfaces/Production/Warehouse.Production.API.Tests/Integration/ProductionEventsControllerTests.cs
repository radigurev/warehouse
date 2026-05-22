using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Warehouse.Production.API.Tests.Fixtures;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Tests.Integration;

/// <summary>
/// Integration tests for the production events controller (immutable audit log read API).
/// <para>Covers SDD-PROD-001 §2.6.</para>
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
[Category("Integration")]
public sealed class ProductionEventsControllerTests : ProductionApiTestBase
{
    [Test]
    public async Task Search_NoFilters_Returns200()
    {
        // Arrange — events are produced as a side-effect of any state change. Create one order
        // so at least one event ("ProductionOrderCreated") is persisted.
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read",
            "production-events:read");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        await CreateProductionOrderAndReadAsync(client, wc.Id);

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/production-events");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PaginatedResponse<ProductionEventDto>? body = await response.Content.ReadFromJsonAsync<PaginatedResponse<ProductionEventDto>>();
        body.Should().NotBeNull();
        body!.Items.Should().HaveCountGreaterOrEqualTo(1);
    }

    [Test]
    public async Task Search_ByEntityType_FiltersCorrectly()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read",
            "production-events:read");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        await CreateProductionOrderAndReadAsync(client, wc.Id);

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/production-events?entityType=ProductionOrder");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PaginatedResponse<ProductionEventDto>? body = await response.Content.ReadFromJsonAsync<PaginatedResponse<ProductionEventDto>>();
        body.Should().NotBeNull();
        body!.Items.Should().OnlyContain(e => e.EntityType == "ProductionOrder");
    }

    [Test]
    public async Task Search_ByEntityId_FiltersCorrectly()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read",
            "production-events:read");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);
        await CreateProductionOrderAndReadAsync(client, wc.Id);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/production-events?entityType=ProductionOrder&entityId={order.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PaginatedResponse<ProductionEventDto>? body = await response.Content.ReadFromJsonAsync<PaginatedResponse<ProductionEventDto>>();
        body.Should().NotBeNull();
        body!.Items.Should().OnlyContain(e => e.EntityId == order.Id);
    }

    [Test]
    public async Task Search_Pagination_ReturnsCorrectPage()
    {
        // Arrange — the spec asks for a "Get_Existing_Returns200" but the events controller
        // exposes only a search endpoint (no /{id}). We substitute a pagination test which
        // exercises the same controller surface and traces back to spec §2.6.
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read",
            "production-events:read");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        await CreateProductionOrderAndReadAsync(client, wc.Id);
        await CreateProductionOrderAndReadAsync(client, wc.Id);
        await CreateProductionOrderAndReadAsync(client, wc.Id);

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/production-events?page=1&pageSize=2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PaginatedResponse<ProductionEventDto>? body = await response.Content.ReadFromJsonAsync<PaginatedResponse<ProductionEventDto>>();
        body.Should().NotBeNull();
        body!.Items.Should().HaveCountLessOrEqualTo(2);
        body.Page.Should().Be(1);
        body.PageSize.Should().Be(2);
    }
}
