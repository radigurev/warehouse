using System.Net;
using FluentAssertions;
using Warehouse.Production.API.Tests.Fixtures;

namespace Warehouse.Production.API.Tests.Integration;

/// <summary>
/// Integration tests for the production service health endpoints (liveness + readiness).
/// <para>Covers SDD-PROD-001 §6.14.</para>
/// </summary>
[TestFixture]
[Category("SDD-PROD-001")]
[Category("Integration")]
public sealed class HealthEndpointTests : ProductionApiTestBase
{
    [Test]
    public async Task HealthLive_Returns200()
    {
        // Arrange
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage response = await client.GetAsync("/health/live");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task HealthReady_Returns200()
    {
        // Arrange — RemoveAll<IHealthCheck>() in the test base wipes all checks so readiness reports healthy.
        HttpClient client = CreateClient();

        // Act
        HttpResponseMessage response = await client.GetAsync("/health/ready");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
