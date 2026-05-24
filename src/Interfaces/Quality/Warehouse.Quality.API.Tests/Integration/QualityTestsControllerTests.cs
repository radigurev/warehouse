using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Tests.Fixtures;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Tests.Integration;

/// <summary>
/// Integration tests for <c>QualityTestsController</c>. Covers SDD-QUAL-001 §6.8.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
[Category("Integration")]
public sealed class QualityTestsControllerTests : QualityApiTestBase
{
    private static CreateQualityTestRequest BuildValidRequest(string code = "QT-INT-1") => new()
    {
        Code = code,
        Name = "Integration Test",
        MeasurementKind = QualityMeasurementKind.Numeric,
        AcceptanceCriteriaJson = "{\"min\":0,\"max\":100}"
    };

    [Test]
    public async Task CreateQualityTest_ValidPayload_Returns201()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.1.
        HttpClient client = CreateAuthenticatedClient("quality-tests:create", "quality-tests:read");

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest("QT-CR-1"));

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            QualityTestDto? dto = await response.Content.ReadFromJsonAsync<QualityTestDto>();
            dto.Should().NotBeNull();
            dto!.Status.Should().Be(QualityTestStatus.Draft);
        }
    }

    [Test]
    public async Task CreateQualityTest_InvalidAcceptanceCriteria_Returns400ProblemDetails()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.6 edge / E7.
        HttpClient client = CreateAuthenticatedClient("quality-tests:create");
        CreateQualityTestRequest request = BuildValidRequest("QT-INV-1") with { AcceptanceCriteriaJson = "{}" };

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/quality-tests", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task CreateQualityTest_DuplicateCodeAndVersion_Returns409()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.6 edge / E6.
        HttpClient client = CreateAuthenticatedClient("quality-tests:create");
        CreateQualityTestRequest request = BuildValidRequest("QT-DUP-1");
        HttpResponseMessage first = await client.PostAsJsonAsync("/api/v1/quality-tests", request);
        first.EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage second = await client.PostAsJsonAsync("/api/v1/quality-tests", request);

        // Assert
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task CreateQualityTest_Unauthenticated_Returns401()
    {
        // Arrange — Covers SDD-QUAL-001 §4 / E36.
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest());

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task CreateQualityTest_MissingPermission_Returns403()
    {
        // Arrange — Covers SDD-QUAL-001 §4 / E35.
        HttpClient client = CreateAuthenticatedClient("quality-tests:read");

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest("QT-NOPERM"));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task GetQualityTest_ExistingId_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.6.
        HttpClient client = CreateAuthenticatedClient("quality-tests:create", "quality-tests:read");
        HttpResponseMessage create = await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest("QT-GET-1"));
        QualityTestDto created = (await create.Content.ReadFromJsonAsync<QualityTestDto>())!;

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/v1/quality-tests/{created.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task GetQualityTest_NonExistent_Returns404()
    {
        // Arrange — Covers SDD-QUAL-001 §4 / E1.
        HttpClient client = CreateAuthenticatedClient("quality-tests:read");

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/quality-tests/99999");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task UpdateQualityTest_DraftStatus_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.3.
        HttpClient client = CreateAuthenticatedClient("quality-tests:create", "quality-tests:update", "quality-tests:read");
        HttpResponseMessage create = await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest("QT-UPD-1"));
        QualityTestDto created = (await create.Content.ReadFromJsonAsync<QualityTestDto>())!;
        UpdateQualityTestRequest update = new() { Name = "Updated", AcceptanceCriteriaJson = "{\"min\":10,\"max\":20}" };

        // Act
        HttpResponseMessage response = await client.PutAsJsonAsync($"/api/v1/quality-tests/{created.Id}", update);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task UpdateQualityTest_ActiveStatus_Returns409QtNotEditable()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.3 / V42.
        HttpClient client = CreateAuthenticatedClient(
            "quality-tests:create", "quality-tests:update", "quality-tests:read");
        HttpResponseMessage create = await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest("QT-ACT-2"));
        QualityTestDto created = (await create.Content.ReadFromJsonAsync<QualityTestDto>())!;
        (await client.PostAsync($"/api/v1/quality-tests/{created.Id}/activate", null)).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PutAsJsonAsync(
            $"/api/v1/quality-tests/{created.Id}",
            new UpdateQualityTestRequest { Name = "Will Fail" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task ActivateQualityTest_ValidDraft_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.4.
        HttpClient client = CreateAuthenticatedClient("quality-tests:create", "quality-tests:update");
        HttpResponseMessage create = await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest("QT-ACT-1"));
        QualityTestDto created = (await create.Content.ReadFromJsonAsync<QualityTestDto>())!;

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/quality-tests/{created.Id}/activate", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task RetireQualityTest_Active_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.4.
        HttpClient client = CreateAuthenticatedClient("quality-tests:create", "quality-tests:update");
        HttpResponseMessage create = await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest("QT-RET-1"));
        QualityTestDto created = (await create.Content.ReadFromJsonAsync<QualityTestDto>())!;
        (await client.PostAsync($"/api/v1/quality-tests/{created.Id}/activate", null)).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/quality-tests/{created.Id}/retire", null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task CreateNewVersion_OfActiveTest_Returns201WithIncrementedVersion()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.5.
        HttpClient client = CreateAuthenticatedClient(
            "quality-tests:create", "quality-tests:update", "quality-tests:read");
        HttpResponseMessage create = await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest("QT-NV-1"));
        QualityTestDto created = (await create.Content.ReadFromJsonAsync<QualityTestDto>())!;
        (await client.PostAsync($"/api/v1/quality-tests/{created.Id}/activate", null)).EnsureSuccessStatusCode();

        // Act
        HttpResponseMessage response = await client.PostAsync($"/api/v1/quality-tests/{created.Id}/new-version", null);

        // Assert
        using (new FluentAssertions.Execution.AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.Created);
            QualityTestDto? dto = await response.Content.ReadFromJsonAsync<QualityTestDto>();
            dto.Should().NotBeNull();
            dto!.Version.Should().Be(2);
            dto.Status.Should().Be(QualityTestStatus.Draft);
        }
    }

    [Test]
    public async Task ListQualityTests_DefaultSort_SortsByCodeAscending()
    {
        // Arrange — Covers SDD-QUAL-001 §2.1.6 (default sort).
        HttpClient client = CreateAuthenticatedClient("quality-tests:create", "quality-tests:read");
        await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest("QT-Z"));
        await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest("QT-A"));
        await client.PostAsJsonAsync("/api/v1/quality-tests", BuildValidRequest("QT-M"));

        // Act
        HttpResponseMessage response = await client.GetAsync("/api/v1/quality-tests");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        PaginatedResponse<QualityTestDto>? body = await response.Content.ReadFromJsonAsync<PaginatedResponse<QualityTestDto>>();
        body!.Items.Select(i => i.Code).Should().ContainInOrder("QT-A", "QT-M", "QT-Z");
    }
}
