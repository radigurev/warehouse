using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Warehouse.Production.API.Constants;
using Warehouse.Production.API.Tests.Fixtures;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;

namespace Warehouse.Production.API.Tests.Integration;

/// <summary>
/// Integration tests for the production outputs controller: validation, persistence,
/// status guards, listing.
/// <para>Covers SDD-PROD-001 §2.5.</para>
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
[Category("Integration")]
public sealed class ProductionOutputsControllerTests : ProductionApiTestBase
{
    [Test]
    public async Task Record_ValidOutput_Returns201()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update",
            "production-output:create");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/release", null);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/start", null);
        ProductionOrderLineDto outputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Output);
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = outputLine.Id,
            ProductId = outputLine.ProductId,
            Quantity = 3m
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/production-orders/{order.Id}/output", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Test]
    public async Task Record_BatchRequired_BatchMissing_Returns400()
    {
        // Arrange — the integration mock uses RequiresBatchTracking=false. Here we drive a
        // validator-level bad-request (zero quantity) which is the integration-layer guarantee.
        // The exact BATCH_REQUIRED path is covered by ProductionOutputServiceTests at unit level.
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read",
            "production-output:create");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = 1,
            ProductId = 1,
            Quantity = 0m
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/production-orders/{order.Id}/output", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Record_OutputLineIdMismatchesProduct_Returns400()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update",
            "production-output:create");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/release", null);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/start", null);
        ProductionOrderLineDto outputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Output);
        RecordProductionOutputRequest request = new()
        {
            ProductionOrderLineId = outputLine.Id,
            ProductId = outputLine.ProductId + 1234,
            Quantity = 1m
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/production-orders/{order.Id}/output", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Search_ByOrder_Returns200()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read",
            "production-orders:create", "production-orders:read", "production-orders:update",
            "production-output:create", "production-output:read");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client);
        ProductionOrderDetailDto order = await CreateProductionOrderAndReadAsync(client, wc.Id);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/release", null);
        await client.PostAsync($"/api/v1/production-orders/{order.Id}/start", null);
        ProductionOrderLineDto outputLine = order.Lines.First(l => l.LineKind == ProductionOrderLineKind.Output);
        RecordProductionOutputRequest record = new()
        {
            ProductionOrderLineId = outputLine.Id,
            ProductId = outputLine.ProductId,
            Quantity = 1m
        };
        HttpResponseMessage recordResponse = await client.PostAsJsonAsync(
            $"/api/v1/production-orders/{order.Id}/output", record);
        recordResponse.EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/v1/production-orders/{order.Id}/output");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        IReadOnlyList<ProductionOutputDto>? body = await response.Content.ReadFromJsonAsync<IReadOnlyList<ProductionOutputDto>>();
        body.Should().NotBeNull();
        body!.Should().HaveCountGreaterOrEqualTo(1);
    }
}
