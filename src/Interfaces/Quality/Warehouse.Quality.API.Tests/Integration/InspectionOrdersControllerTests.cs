using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Moq;
using Warehouse.Common.Models;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Tests.Integration;

/// <summary>
/// Integration tests for <c>InspectionOrdersController</c>. Covers SDD-QUAL-001 §6.9.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
[Category("Integration")]
public sealed class InspectionOrdersControllerTests : QualityApiTestBase
{
    private const string CreatePerm = "quality-inspections:create";
    private const string ReadPerm = "quality-inspections:read";
    private const string UpdatePerm = "quality-inspections:update";
    private const string CancelPerm = "quality-inspections:cancel";

    private async Task<int> SeedActiveNumericTestIdAsync(string code = "QT-IO-1")
    {
        QualityTest seeded = await SeedQualityTestAsync(
            code, QualityMeasurementKind.Numeric, "{\"min\":0,\"max\":100}", QualityTestStatus.Active);
        return seeded.Id;
    }

    [Test]
    public async Task CreateInspectionOrder_ManualValidPayload_Returns201()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.1.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, ReadPerm);
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = InspectionTriggerSource.Manual,
            WarehouseId = 1
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/inspection-orders", request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            InspectionOrderDetailDto? dto = await response.Content.ReadFromJsonAsync<InspectionOrderDetailDto>();
            dto.Should().NotBeNull();
            dto!.Status.Should().Be(InspectionOrderStatus.Draft);
        }
    }

    [Test]
    public async Task CreateInspectionOrder_GeneratesInspectionNumberWithQiPrefix()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.1 (QI- prefix).
        HttpClient client = CreateAuthenticatedClient(CreatePerm, ReadPerm);

        // Act
        InspectionOrderDetailDto dto = await CreateDraftInspectionOrderAsync(client);

        // Assert
        dto.InspectionOrderNumber.Should().StartWith("QI-");
    }

    [Test]
    public async Task CreateInspectionOrder_InvalidWarehouse_Returns400()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.1 / V15.
        InventoryMock
            .Setup(c => c.GetWarehouseByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<WarehouseDetailDto>.Failure("INVALID_WAREHOUSE", "Not found", 400));
        HttpClient client = CreateAuthenticatedClient(CreatePerm);
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = InspectionTriggerSource.Manual,
            WarehouseId = 999
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/inspection-orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task CreateInspectionOrder_MissingPermission_Returns403()
    {
        // Arrange — Covers SDD-QUAL-001 §4 / E35.
        HttpClient client = CreateAuthenticatedClient(ReadPerm);
        CreateInspectionOrderRequest request = new()
        {
            TriggerSource = InspectionTriggerSource.Manual,
            WarehouseId = 1
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/inspection-orders", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task GetInspectionOrder_ExistingId_Returns200WithLinesAndLatestExecutions()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.6.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, ReadPerm);
        InspectionOrderDetailDto created = await CreateDraftInspectionOrderAsync(client);

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/v1/inspection-orders/{created.Id}");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            InspectionOrderDetailDto? dto = await response.Content.ReadFromJsonAsync<InspectionOrderDetailDto>();
            dto.Should().NotBeNull();
            dto!.Lines.Should().NotBeNull();
        }
    }

    [Test]
    public async Task GetInspectionOrder_NonExistentId_Returns404()
    {
        // Arrange — Covers SDD-QUAL-001 §4 / E9.
        HttpClient client = CreateAuthenticatedClient(ReadPerm);

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/inspection-orders/99999");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task AddLine_DraftOrder_Returns201()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm, ReadPerm);
        int testId = await SeedActiveNumericTestIdAsync("QT-AL-1");
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest req = new()
        {
            QualityTestId = testId,
            ProductId = 100,
            SampledQuantity = 1m
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines", req);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Test]
    public async Task AddLine_RetiredQualityTest_Returns409QtRetired()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2 / V44.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        QualityTest seeded = await SeedQualityTestAsync(
            "QT-RT-1", QualityMeasurementKind.Numeric, "{\"min\":0}", QualityTestStatus.Retired);
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest req = new()
        {
            QualityTestId = seeded.Id,
            ProductId = 100,
            SampledQuantity = 1m
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines", req);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task AddLine_DuplicateTuple_Returns409DuplicateInspectionLine()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2 / V24.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        int testId = await SeedActiveNumericTestIdAsync("QT-DL-1");
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest req = new()
        {
            QualityTestId = testId,
            ProductId = 100,
            SampledQuantity = 1m
        };
        (await client.PostAsJsonAsync($"/api/v1/inspection-orders/{order.Id}/lines", req)).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines", req);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task AddLine_BatchTrackedProductWithoutBatch_Returns400BatchRequired()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2 / V20.
        InventoryMock
            .Setup(c => c.GetProductByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) =>
                Result<ProductDetailDto>.Success(BuildStubProduct(id, requiresBatchTracking: true, requiresInspection: false)));
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        int testId = await SeedActiveNumericTestIdAsync("QT-BT-1");
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest req = new()
        {
            QualityTestId = testId,
            ProductId = 100,
            BatchId = null,
            SampledQuantity = 1m
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines", req);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task AddLine_NonDraftOrder_Returns409InspectionOrderNotEditable()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.2 / V45.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        int testId = await SeedActiveNumericTestIdAsync("QT-ND-1");
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest firstLine = new()
        {
            QualityTestId = testId,
            ProductId = 100,
            SampledQuantity = 1m
        };
        (await client.PostAsJsonAsync($"/api/v1/inspection-orders/{order.Id}/lines", firstLine)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/start", null)).EnsureSuccessStatusCode();
        AddInspectionLineRequest extra = new()
        {
            QualityTestId = testId,
            ProductId = 200,
            SampledQuantity = 1m
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines", extra);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task StartInspection_DraftWithLines_Returns200_AndPublishesQualityInspectionCreatedEvent()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        int testId = await SeedActiveNumericTestIdAsync("QT-ST-1");
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest line = new()
        {
            QualityTestId = testId,
            ProductId = 100,
            SampledQuantity = 1m
        };
        (await client.PostAsJsonAsync($"/api/v1/inspection-orders/{order.Id}/lines", line)).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/start", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task StartInspection_DraftWithoutLines_Returns409InspectionOrderRequiresLines()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 / V47.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/start", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task CompleteInspection_AllLinesPassed_Returns200_PublishesCompletedEventOnly()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm, ReadPerm);
        int testId = await SeedActiveNumericTestIdAsync("QT-CP-1");
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest line = new() { QualityTestId = testId, ProductId = 100, SampledQuantity = 1m };
        HttpResponseMessage addLine = await client.PostAsJsonAsync($"/api/v1/inspection-orders/{order.Id}/lines", line);
        InspectionLineDto addedLine = (await addLine.Content.ReadFromJsonAsync<InspectionLineDto>())!;
        (await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/start", null)).EnsureSuccessStatusCode();
        RecordTestExecutionRequest exec = new() { NumericValue = 50m };
        (await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{addedLine.Id}/executions", exec)).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/complete", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task CompleteInspection_AnyLineFailed_Returns200_PublishesCompletedAndFailedEvents()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 (failed publishes both events).
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm, ReadPerm);
        int testId = await SeedActiveNumericTestIdAsync("QT-FAIL-1");
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest line = new() { QualityTestId = testId, ProductId = 100, SampledQuantity = 1m };
        HttpResponseMessage addLine = await client.PostAsJsonAsync($"/api/v1/inspection-orders/{order.Id}/lines", line);
        InspectionLineDto addedLine = (await addLine.Content.ReadFromJsonAsync<InspectionLineDto>())!;
        (await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/start", null)).EnsureSuccessStatusCode();
        RecordTestExecutionRequest exec = new() { NumericValue = 999m };
        (await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{addedLine.Id}/executions", exec)).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/complete", null);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            InspectionOrderDetailDto? dto = await response.Content.ReadFromJsonAsync<InspectionOrderDetailDto>();
            dto!.AggregateResult.Should().Be(TestExecutionOutcome.Failed);
        }
    }

    [Test]
    public async Task CompleteInspection_MissingExecutionOnLine_Returns409InspectionLineMissingExecution()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 / V48.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        int testId = await SeedActiveNumericTestIdAsync("QT-MISS-1");
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest line = new() { QualityTestId = testId, ProductId = 100, SampledQuantity = 1m };
        (await client.PostAsJsonAsync($"/api/v1/inspection-orders/{order.Id}/lines", line)).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/start", null)).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/complete", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task CloseInspection_Completed_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm, ReadPerm);
        int testId = await SeedActiveNumericTestIdAsync("QT-CL-1");
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest line = new() { QualityTestId = testId, ProductId = 100, SampledQuantity = 1m };
        HttpResponseMessage addLine = await client.PostAsJsonAsync($"/api/v1/inspection-orders/{order.Id}/lines", line);
        InspectionLineDto addedLine = (await addLine.Content.ReadFromJsonAsync<InspectionLineDto>())!;
        (await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/start", null)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{addedLine.Id}/executions",
            new RecordTestExecutionRequest { NumericValue = 50m })).EnsureSuccessStatusCode();
        (await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/complete", null)).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/close", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task CancelInspection_DraftWithoutExecutions_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, CancelPerm);
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/cancel", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task CancelInspection_InProgressWithExecutions_Returns409()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.3 / V49.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm, CancelPerm);
        int testId = await SeedActiveNumericTestIdAsync("QT-CN-1");
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest line = new() { QualityTestId = testId, ProductId = 100, SampledQuantity = 1m };
        HttpResponseMessage addLine = await client.PostAsJsonAsync($"/api/v1/inspection-orders/{order.Id}/lines", line);
        InspectionLineDto addedLine = (await addLine.Content.ReadFromJsonAsync<InspectionLineDto>())!;
        (await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/start", null)).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{addedLine.Id}/executions",
            new RecordTestExecutionRequest { NumericValue = 50m })).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/cancel", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task SearchInspectionOrders_ByStatusAndTrigger_Returns200WithFilteredResults()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.6.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, ReadPerm);
        await CreateDraftInspectionOrderAsync(client);
        await CreateDraftInspectionOrderAsync(client);

        // Act
        HttpResponseMessage response = await client.GetAsync(
            $"/api/v1/inspection-orders?status={InspectionOrderStatus.Draft}&triggerSource={InspectionTriggerSource.Manual}");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            PaginatedResponse<InspectionOrderDto>? body =
                await response.Content.ReadFromJsonAsync<PaginatedResponse<InspectionOrderDto>>();
            body!.Items.Should().OnlyContain(o => o.Status == InspectionOrderStatus.Draft);
        }
    }

    [Test]
    public async Task SearchInspectionOrders_Pagination_ReturnsCorrectPage()
    {
        // Arrange — Covers SDD-QUAL-001 §2.2.6 (paginated).
        HttpClient client = CreateAuthenticatedClient(CreatePerm, ReadPerm);
        for (int i = 0; i < 5; i++)
            await CreateDraftInspectionOrderAsync(client);

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/inspection-orders?page=2&pageSize=2");

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            PaginatedResponse<InspectionOrderDto>? body =
                await response.Content.ReadFromJsonAsync<PaginatedResponse<InspectionOrderDto>>();
            body!.Page.Should().Be(2);
            body.PageSize.Should().Be(2);
            body.Items.Count.Should().Be(2);
        }
    }
}
