using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Tests.Integration;

/// <summary>
/// Integration tests for <c>QualityEventsController</c>. Covers SDD-QUAL-001 §6.12.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
[Category("Integration")]
public sealed class QualityEventsControllerTests : QualityApiTestBase
{
    private const string CreateOrderPerm = "quality-inspections:create";
    private const string ReadPerm = "quality-events:read";

    private async Task SeedAtLeastOneEventAsync()
    {
        HttpClient seed = CreateAuthenticatedClient(CreateOrderPerm);
        await CreateDraftInspectionOrderAsync(seed);
    }

    [Test]
    public async Task ListEvents_ByEventType_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5.
        await SeedAtLeastOneEventAsync();
        HttpClient client = CreateAuthenticatedClient(ReadPerm);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/quality-events?eventType={QualityEventTypes.InspectionOrderCreated}");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            PaginatedResponse<QualityEventDto>? body =
                await response.Content.ReadFromJsonAsync<PaginatedResponse<QualityEventDto>>();
            body!.Items.Should().OnlyContain(e => e.EventType == QualityEventTypes.InspectionOrderCreated);
        }
    }

    [Test]
    public async Task ListEvents_ByEntityTypeAndId_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5.
        await SeedAtLeastOneEventAsync();
        HttpClient client = CreateAuthenticatedClient(ReadPerm);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/quality-events?entityType={QualityEntityTypes.InspectionOrder}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task ListEvents_ByInspectionOrderNumber_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5.
        await SeedAtLeastOneEventAsync();
        HttpClient client = CreateAuthenticatedClient(ReadPerm);

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/quality-events?inspectionOrderNumber=QI");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task ListEvents_ByDateRange_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5.
        await SeedAtLeastOneEventAsync();
        HttpClient client = CreateAuthenticatedClient(ReadPerm);
        string dateFrom = DateTime.UtcNow.AddDays(-1).ToString("o");

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/v1/quality-events?dateFrom={dateFrom}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task ListEvents_Pagination_ReturnsCorrectPage()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5 (pagination).
        for (int i = 0; i < 3; i++)
            await SeedAtLeastOneEventAsync();
        HttpClient client = CreateAuthenticatedClient(ReadPerm);

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/quality-events?page=1&pageSize=2");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            PaginatedResponse<QualityEventDto>? body =
                await response.Content.ReadFromJsonAsync<PaginatedResponse<QualityEventDto>>();
            body!.PageSize.Should().Be(2);
        }
    }
}
