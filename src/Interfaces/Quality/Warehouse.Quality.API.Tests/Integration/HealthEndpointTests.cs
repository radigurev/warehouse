using System.Net;
using FluentAssertions;
using Warehouse.Quality.API.Tests.Fixtures;

namespace Warehouse.Quality.API.Tests.Integration;

/// <summary>
/// Integration tests for the quality service health endpoints (liveness + readiness).
/// Covers SDD-QUAL-001 §6.15.
/// </summary>
[TestFixture]
[Category("SDD-QUAL-001")]
[Category("Integration")]
public sealed class HealthEndpointTests : QualityApiTestBase
{
    [Test]
    public async Task GetHealthLiveness_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §6.15.
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage response = await client.GetAsync("/health/live");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task GetHealthReadiness_DbAndRabbitUp_Returns200()
    {
        // Arrange — Covers SDD-QUAL-001 §6.15. The test base removes all IHealthCheck
        // registrations so readiness reports healthy without real infrastructure.
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage response = await client.GetAsync("/health/ready");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    [Ignore("Reason: Verifying the RabbitMQ-down -> 503 path requires a real readiness check; the test base replaces all checks with no-ops. Covered by Infrastructure-level health tests under SDD-INFRA-001.")]
    public async Task GetHealthReadiness_RabbitDown_Returns503()
    {
        // Arrange — Covers SDD-QUAL-001 §6.15.
        await Task.CompletedTask;
    }
}
