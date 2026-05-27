using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Infrastructure.Tests.Correlation;

/// <summary>
/// Unit tests for <see cref="InboundCorrelationFilter{T}"/>.
/// <para>Links to specification CHG-ENH-008 §2.1 B1-B5, §2.3 B11, B12, B19.</para>
/// </summary>
[TestFixture]
[Category("CHG-ENH-008")]
public sealed class InboundCorrelationFilterTests
{
    private MutableCorrelationIdAccessor _accessor = null!;
    private IServiceProvider _serviceProvider = null!;
    private Mock<IPipe<ConsumeContext<MaterialConsumedEvent>>> _mockNextPipe = null!;
    private Mock<IPipe<ConsumeContext<FakeNonCorrelatedMessage>>> _mockNonCorrelatedPipe = null!;

    [SetUp]
    public void SetUp()
    {
        _accessor = new MutableCorrelationIdAccessor();

        ServiceCollection services = new();
        services.AddSingleton<IMutableCorrelationIdAccessor>(_accessor);
        _serviceProvider = services.BuildServiceProvider();

        _mockNextPipe = new Mock<IPipe<ConsumeContext<MaterialConsumedEvent>>>();
        _mockNextPipe
            .Setup(p => p.Send(It.IsAny<ConsumeContext<MaterialConsumedEvent>>()))
            .Returns(Task.CompletedTask);

        _mockNonCorrelatedPipe = new Mock<IPipe<ConsumeContext<FakeNonCorrelatedMessage>>>();
        _mockNonCorrelatedPipe
            .Setup(p => p.Send(It.IsAny<ConsumeContext<FakeNonCorrelatedMessage>>()))
            .Returns(Task.CompletedTask);
    }

    /// <summary>
    /// Builds a Moq-backed <see cref="ConsumeContext{T}"/> wired to the test's service
    /// provider via the standard MassTransit payload lookup contract.
    /// </summary>
    private Mock<ConsumeContext<T>> BuildConsumeContext<T>(T message) where T : class
    {
        Mock<ConsumeContext<T>> mockContext = new();
        mockContext.Setup(c => c.Message).Returns(message);
        mockContext.Setup(c => c.CancellationToken).Returns(CancellationToken.None);

        IServiceProvider? provider = _serviceProvider;
        mockContext
            .Setup(c => c.TryGetPayload(out provider))
            .Returns(true);

        return mockContext;
    }

    /// <summary>
    /// Builds a fully-populated <see cref="MaterialConsumedEvent"/> with the given correlation ID.
    /// </summary>
    private static MaterialConsumedEvent BuildEvent(string? correlationId)
    {
        return new MaterialConsumedEvent
        {
            ProductionOrderId = 7,
            ProductionOrderNumber = "MO-20260523-0001",
            MaterialConsumptionId = 42,
            ProductId = 11,
            WarehouseId = 3,
            Quantity = 5m,
            ConsumedByUserId = 99,
            ConsumedAtUtc = DateTime.UtcNow,
            CorrelationId = correlationId
        };
    }

    [Test]
    public async Task InboundCorrelationFilter_MessageWithCorrelationId_SetsMutableAccessor()
    {
        // Arrange — Covers CHG-ENH-008 §2.1 Rule B3 (filter assigns inbound CorrelationId to the scoped mutable accessor).
        InboundCorrelationFilter<MaterialConsumedEvent> sut = new();
        MaterialConsumedEvent evt = BuildEvent("abc-123");
        Mock<ConsumeContext<MaterialConsumedEvent>> mockContext = BuildConsumeContext(evt);

        // Act
        await sut.Send(mockContext.Object, _mockNextPipe.Object).ConfigureAwait(false);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(_accessor.CorrelationId, Is.EqualTo("abc-123"));
            _mockNextPipe.Verify(p => p.Send(mockContext.Object), Times.Once);
        });
    }

    [Test]
    public async Task InboundCorrelationFilter_MessageWithoutCorrelationId_DoesNotOverwriteAccessor()
    {
        // Arrange — Covers CHG-ENH-008 §2.3 Rule B11 (null/empty/whitespace CorrelationId MUST NOT overwrite the mutable accessor).
        InboundCorrelationFilter<MaterialConsumedEvent> sut = new();
        string[] noOpValues = new[] { null!, string.Empty, "   ", "\t" };

        foreach (string? candidate in noOpValues)
        {
            _accessor.CorrelationId = "preset";
            MaterialConsumedEvent evt = BuildEvent(candidate);
            Mock<ConsumeContext<MaterialConsumedEvent>> mockContext = BuildConsumeContext(evt);

            // Act
            await sut.Send(mockContext.Object, _mockNextPipe.Object).ConfigureAwait(false);

            // Assert
            Assert.That(_accessor.CorrelationId, Is.EqualTo("preset"),
                $"Filter must not overwrite accessor when inbound CorrelationId is '{candidate ?? "<null>"}'.");
        }
    }

    [Test]
    public async Task InboundCorrelationFilter_NonCorrelatedMessage_NoOp()
    {
        // Arrange — Covers CHG-ENH-008 §2.3 Rule B19 (filter no-ops when the message type does not implement ICorrelatedEvent).
        _accessor.CorrelationId = "preset";
        InboundCorrelationFilter<FakeNonCorrelatedMessage> sut = new();
        FakeNonCorrelatedMessage message = new();
        Mock<ConsumeContext<FakeNonCorrelatedMessage>> mockContext = BuildConsumeContext(message);

        // Act
        await sut.Send(mockContext.Object, _mockNonCorrelatedPipe.Object).ConfigureAwait(false);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(_accessor.CorrelationId, Is.EqualTo("preset"));
            _mockNonCorrelatedPipe.Verify(p => p.Send(mockContext.Object), Times.Once);
        });
    }

    [Test]
    public void InboundCorrelationFilter_DownstreamThrows_ExceptionPropagates()
    {
        // Arrange — Covers CHG-ENH-008 §2.3 Rule B12 / §4 E2 (filter MUST NOT catch downstream consumer exceptions).
        InboundCorrelationFilter<MaterialConsumedEvent> sut = new();
        MaterialConsumedEvent evt = BuildEvent("xyz-999");
        Mock<ConsumeContext<MaterialConsumedEvent>> mockContext = BuildConsumeContext(evt);

        InvalidOperationException expected = new("downstream consumer blew up");
        _mockNextPipe
            .Setup(p => p.Send(It.IsAny<ConsumeContext<MaterialConsumedEvent>>()))
            .ThrowsAsync(expected);

        // Act
        InvalidOperationException? thrown = Assert.ThrowsAsync<InvalidOperationException>(
            async () => await sut.Send(mockContext.Object, _mockNextPipe.Object).ConfigureAwait(false));

        // Assert
        Assert.That(thrown, Is.SameAs(expected));
    }

    /// <summary>
    /// Stand-in plain class for B19 — explicitly does NOT implement <see cref="ICorrelatedEvent"/>.
    /// </summary>
    public sealed class FakeNonCorrelatedMessage
    {
    }
}
