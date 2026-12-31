using FluentAssertions;
using MassTransit;
using Moq;
using NLog;
using NLog.Config;
using NLog.Targets;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Infrastructure.Tests.Correlation;

/// <summary>
/// Unit tests for the fire-and-forget publish method shared by all services.
/// <para>Links to specification SDD-INFRA-001 §2.11.</para>
/// </summary>
[TestFixture]
[Category("SDD-INFRA-001")]
public sealed class CorrelatedPublishExtensionsTests
{
    private MemoryTarget _logTarget = null!;

    [SetUp]
    public void SetUp()
    {
        _logTarget = new MemoryTarget("memory") { Layout = "${level}|${message}" };
        LoggingConfiguration configuration = new();
        configuration.AddRuleForAllLevels(_logTarget);
        LogManager.Configuration = configuration;
    }

    [TearDown]
    public void TearDown()
    {
        LogManager.Configuration = null;
    }

    [Test]
    public async Task PublishWithCorrelationAsync_PublishFails_LogsWarningAndReturns()
    {
        // Arrange
        CustomerCreatedEvent created = new()
        {
            CustomerId = 7,
            Code = "ACME-001",
            Name = "Acme Corp",
            CategoryId = null,
            CreatedByUserId = 1,
            CreatedAt = new DateTime(2026, 12, 30, 8, 15, 0, DateTimeKind.Utc)
        };
        Mock<IPublishEndpoint> mockEndpoint = new();
        mockEndpoint
            .Setup(e => e.Publish(created, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Broker unreachable"));

        // Act
        await mockEndpoint.Object.PublishWithCorrelationAsync(
            created, Mock.Of<ICorrelationIdAccessor>(a => a.CorrelationId == "corr-1"), CancellationToken.None);

        // Assert
        created.CorrelationId.Should().Be("corr-1");
        _logTarget.Logs.Should().ContainSingle()
            .Which.Should().StartWith("Warn|").And.Contain("CustomerCreatedEvent").And.Contain("ACME-001").And.Contain("corr-1");
    }
}
