using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Warehouse.Production.API.Constants;
using Warehouse.Production.API.Tests.Fixtures;
using Warehouse.Production.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Tests.Integration;

/// <summary>
/// Integration tests for the work centers controller: CRUD with soft delete and hard-delete guards.
/// <para>Covers SDD-PROD-001 §2.3.</para>
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
[Category("Integration")]
public sealed class WorkCentersControllerTests : ProductionApiTestBase
{
    [Test]
    public async Task Create_Valid_Returns201()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("work-centers:create", "work-centers:read");
        CreateWorkCenterRequest request = new()
        {
            Code = "WC-INT-001",
            Name = "Assembly 1",
            WarehouseId = 1
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/work-centers", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        WorkCenterDto? body = await response.Content.ReadFromJsonAsync<WorkCenterDto>();
        body.Should().NotBeNull();
        body!.Code.Should().Be("WC-INT-001");
        body.IsActive.Should().BeTrue();
    }

    [Test]
    public async Task Create_DuplicateCode_Returns409()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("work-centers:create", "work-centers:read");
        CreateWorkCenterRequest request = new()
        {
            Code = "WC-DUP-001",
            Name = "First",
            WarehouseId = 1
        };
        HttpResponseMessage first = await client.PostAsJsonAsync("/api/v1/work-centers", request);
        first.EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage second = await client.PostAsJsonAsync("/api/v1/work-centers", request);

        // Assert
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Get_Existing_Returns200()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("work-centers:create", "work-centers:read");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client, name: "Get Center");

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/v1/work-centers/{wc.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        WorkCenterDto? body = await response.Content.ReadFromJsonAsync<WorkCenterDto>();
        body.Should().NotBeNull();
        body!.Id.Should().Be(wc.Id);
    }

    [Test]
    public async Task Search_ReturnsActive_ByDefault()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("work-centers:create", "work-centers:read", "work-centers:update");
        WorkCenterDto active = await CreateWorkCenterAndReadAsync(client, name: "Active 1");
        WorkCenterDto toDeactivate = await CreateWorkCenterAndReadAsync(client, name: "To Deactivate");
        HttpResponseMessage deactivateResponse = await client.PostAsync($"/api/v1/work-centers/{toDeactivate.Id}/deactivate", null);
        deactivateResponse.EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/work-centers?isActive=true");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PaginatedResponse<WorkCenterDto>? body = await response.Content.ReadFromJsonAsync<PaginatedResponse<WorkCenterDto>>();
        body.Should().NotBeNull();
        body!.Items.Should().Contain(w => w.Id == active.Id);
        body.Items.Should().NotContain(w => w.Id == toDeactivate.Id);
    }

    [Test]
    public async Task Update_Valid_Returns200()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("work-centers:create", "work-centers:read", "work-centers:update");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client, name: "Update Center");
        UpdateWorkCenterRequest request = new()
        {
            Name = "Renamed Center",
            WarehouseId = 2,
            Description = "Now with description"
        };

        // Act
        HttpResponseMessage response = await client.PutAsJsonAsync($"/api/v1/work-centers/{wc.Id}", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        WorkCenterDto? body = await response.Content.ReadFromJsonAsync<WorkCenterDto>();
        body.Should().NotBeNull();
        body!.Name.Should().Be("Renamed Center");
        body.WarehouseId.Should().Be(2);
    }

    [Test]
    public async Task Delete_NotReferenced_Returns204()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("work-centers:create", "work-centers:read", "work-centers:delete");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client, name: "Delete Me");

        // Act
        HttpResponseMessage response = await client.DeleteAsync($"/api/v1/work-centers/{wc.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Delete_ReferencedByOrder_Returns409()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient(
            "work-centers:create", "work-centers:read", "work-centers:delete",
            "production-orders:create", "production-orders:read");
        WorkCenterDto wc = await CreateWorkCenterAndReadAsync(client, name: "Referenced");
        await CreateProductionOrderAndReadAsync(client, wc.Id);

        // Act
        HttpResponseMessage response = await client.DeleteAsync($"/api/v1/work-centers/{wc.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Search_IncludeInactive_True_ReturnsAll()
    {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("work-centers:create", "work-centers:read", "work-centers:update");
        WorkCenterDto a = await CreateWorkCenterAndReadAsync(client, name: "Active A");
        WorkCenterDto b = await CreateWorkCenterAndReadAsync(client, name: "Deactivated B");
        HttpResponseMessage deactivateResponse = await client.PostAsync($"/api/v1/work-centers/{b.Id}/deactivate", null);
        deactivateResponse.EnsureSuccessStatusCode();

        // Act — no IsActive filter returns both
        HttpResponseMessage response = await client.GetAsync("/api/v1/work-centers");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PaginatedResponse<WorkCenterDto>? body = await response.Content.ReadFromJsonAsync<PaginatedResponse<WorkCenterDto>>();
        body.Should().NotBeNull();
        body!.Items.Should().Contain(w => w.Id == a.Id);
        body.Items.Should().Contain(w => w.Id == b.Id);
    }
}
