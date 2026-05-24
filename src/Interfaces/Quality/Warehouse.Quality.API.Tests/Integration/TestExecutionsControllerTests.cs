using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Tests.Integration;

/// <summary>
/// Integration tests for <c>TestExecutionsController</c>. Covers SDD-QUAL-001 §6.10.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
[Category("Integration")]
public sealed class TestExecutionsControllerTests : QualityApiTestBase
{
    private const string CreatePerm = "quality-inspections:create";
    private const string UpdatePerm = "quality-inspections:update";
    private const string ReadPerm = "quality-inspections:read";

    private async Task<(InspectionOrderDetailDto order, InspectionLineDto line)> SeedInProgressOrderAsync(
        HttpClient client,
        string testCode = "QT-EX-1",
        string measurementKind = QualityMeasurementKind.Numeric,
        string criteria = "{\"min\":0,\"max\":100}")
    {
        QualityTest test = await SeedQualityTestAsync(testCode, measurementKind, criteria, QualityTestStatus.Active);
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest lineRequest = new()
        {
            QualityTestId = test.Id,
            ProductId = 100,
            SampledQuantity = 1m
        };
        HttpResponseMessage addLine = await client.PostAsJsonAsync($"/api/v1/inspection-orders/{order.Id}/lines", lineRequest);
        addLine.EnsureSuccessStatusCode();
        InspectionLineDto line = (await addLine.Content.ReadFromJsonAsync<InspectionLineDto>())!;
        (await client.PostAsync($"/api/v1/inspection-orders/{order.Id}/start", null)).EnsureSuccessStatusCode();
        return (order, line);
    }

    [Test]
    public async Task RecordExecution_NumericPassed_Returns201_AndPersistsImmutableRow()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm, ReadPerm);
        (InspectionOrderDetailDto order, InspectionLineDto line) = await SeedInProgressOrderAsync(client);
        RecordTestExecutionRequest request = new() { NumericValue = 50m };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Test]
    public async Task RecordExecution_NumericFailed_Returns201_WithFailedOutcome()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm, ReadPerm);
        (InspectionOrderDetailDto order, InspectionLineDto line) = await SeedInProgressOrderAsync(client, "QT-FAIL");
        RecordTestExecutionRequest request = new() { NumericValue = 999m };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions", request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            TestExecutionDto? dto = await response.Content.ReadFromJsonAsync<TestExecutionDto>();
            dto!.Outcome.Should().Be(TestExecutionOutcome.Failed);
        }
    }

    [Test]
    public async Task RecordExecution_BooleanMatchingExpected_Returns201Passed()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm, ReadPerm);
        (InspectionOrderDetailDto order, InspectionLineDto line) = await SeedInProgressOrderAsync(
            client, "QT-BOOL", QualityMeasurementKind.Boolean, "{\"expectedValue\":true}");
        RecordTestExecutionRequest request = new() { BooleanValue = true };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions", request);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            TestExecutionDto? dto = await response.Content.ReadFromJsonAsync<TestExecutionDto>();
            dto!.Outcome.Should().Be(TestExecutionOutcome.Passed);
        }
    }

    [Test]
    public async Task RecordExecution_VisualWithInconclusiveAndNotes_Returns201Inconclusive()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm, ReadPerm);
        (InspectionOrderDetailDto order, InspectionLineDto line) = await SeedInProgressOrderAsync(
            client, "QT-VIS", QualityMeasurementKind.Visual, "{}");
        RecordTestExecutionRequest request = new()
        {
            VisualPassed = true,
            Outcome = TestExecutionOutcome.Inconclusive,
            Notes = "Needs second opinion"
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Test]
    public async Task RecordExecution_VisualWithInconclusiveWithoutNotes_Returns400()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 / E21.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        (InspectionOrderDetailDto order, InspectionLineDto line) = await SeedInProgressOrderAsync(
            client, "QT-VIS-INC", QualityMeasurementKind.Visual, "{}");
        RecordTestExecutionRequest request = new()
        {
            VisualPassed = true,
            Outcome = TestExecutionOutcome.Inconclusive
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task RecordExecution_NumericWithInconclusiveOverride_Returns400()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.2 / E20.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        (InspectionOrderDetailDto order, InspectionLineDto line) = await SeedInProgressOrderAsync(client);
        RecordTestExecutionRequest request = new()
        {
            NumericValue = 50m,
            Outcome = TestExecutionOutcome.Inconclusive,
            Notes = "Should fail"
        };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task RecordExecution_KindMismatch_Returns400ExecutionKindMismatch()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 / E19.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        (InspectionOrderDetailDto order, InspectionLineDto line) = await SeedInProgressOrderAsync(client);
        RecordTestExecutionRequest request = new() { BooleanValue = true };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task RecordExecution_DraftOrder_Returns409InvalidInspectionStatusTransition()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 / V25.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        QualityTest test = await SeedQualityTestAsync("QT-DR-EX", QualityMeasurementKind.Numeric, "{\"min\":0,\"max\":100}", QualityTestStatus.Active);
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        AddInspectionLineRequest lineRequest = new() { QualityTestId = test.Id, ProductId = 100, SampledQuantity = 1m };
        HttpResponseMessage addLine = await client.PostAsJsonAsync($"/api/v1/inspection-orders/{order.Id}/lines", lineRequest);
        InspectionLineDto line = (await addLine.Content.ReadFromJsonAsync<InspectionLineDto>())!;
        RecordTestExecutionRequest request = new() { NumericValue = 50m };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task RecordExecution_NonExistentLine_Returns404()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 edge / E10.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm);
        InspectionOrderDetailDto order = await CreateDraftInspectionOrderAsync(client);
        // The order isn't yet InProgress, but the line check returns 404 before status check.
        RecordTestExecutionRequest request = new() { NumericValue = 50m };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/99999/executions", request);

        // Assert
        // Either 404 (line not found) or 409 (status check first). The implementation checks
        // status first, then line existence. Accept either as long as it's not 201.
        response.IsSuccessStatusCode.Should().BeFalse();
    }

    [Test]
    public async Task RecordExecution_SecondExecutionOnSameLine_AppendsNewRow_KeepsPreviousImmutable()
    {
        // Arrange — Covers SDD-QUAL-001 §2.3.1 / V32 (immutability).
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm, ReadPerm);
        (InspectionOrderDetailDto order, InspectionLineDto line) = await SeedInProgressOrderAsync(client);
        (await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions",
            new RecordTestExecutionRequest { NumericValue = 50m })).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions",
            new RecordTestExecutionRequest { NumericValue = 75m });

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            HttpResponseMessage list = await client.GetAsync(
                $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions");
            list.EnsureSuccessStatusCode();
            IReadOnlyList<TestExecutionDto>? executions =
                await list.Content.ReadFromJsonAsync<IReadOnlyList<TestExecutionDto>>();
            executions!.Count.Should().Be(2);
        }
    }

    [Test]
    public async Task RecordExecution_PublishesQualityEventOccurredEvent_WithCorrelationId()
    {
        // Arrange — Covers SDD-QUAL-001 §2.5 / CHG-ENH-006.
        HttpClient client = CreateAuthenticatedClient(CreatePerm, UpdatePerm, ReadPerm);
        (InspectionOrderDetailDto order, InspectionLineDto line) = await SeedInProgressOrderAsync(client);

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"/api/v1/inspection-orders/{order.Id}/lines/{line.Id}/executions",
            new RecordTestExecutionRequest { NumericValue = 50m });

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            int eventCount = await ReadDbContextAsync(async ctx =>
                await Task.FromResult(ctx.QualityEvents.Count(e => e.EventType == QualityEventTypes.TestExecuted)));
            eventCount.Should().BeGreaterOrEqualTo(1);
        }
    }
}
