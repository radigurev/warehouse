using AutoMapper;
using FluentAssertions;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using Warehouse.Common.Models;
using Warehouse.EventLog.API.Consumers;
using Warehouse.EventLog.API.Services;
using Warehouse.EventLog.DBModel;
using Warehouse.Mapping.Profiles.EventLog;
using Warehouse.ServiceModel.DTOs.EventLog;
using Warehouse.ServiceModel.Events;

namespace Warehouse.EventLog.API.Tests.Unit.Consumers;

/// <summary>
/// Unit tests for the generic consumer that persists every domain event contract.
/// </summary>
[TestFixture]
[Category("SDD-EVTLOG-001")]
public sealed class OperationsEventConsumerTests
{
    private static readonly DateTime Occurred = new(2026, 12, 30, 8, 15, 0, DateTimeKind.Utc);

    private EventLogDbContext _context = null!;

    [SetUp]
    public void SetUp()
    {
        DbContextOptions<EventLogDbContext> options = new DbContextOptionsBuilder<EventLogDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new EventLogDbContext(options);
    }

    [TearDown]
    public void TearDown()
    {
        _context.Dispose();
    }

    /// <summary>
    /// Supplies one message per domain with the record the EventLog API must return for it.
    /// </summary>
    private static IEnumerable<TestCaseData> EventsOfEachDomain()
    {
        yield return new TestCaseData(
            new AuthAuditLoggedEvent { UserId = null, Action = "AssignRole", Resource = "roles", Details = "p1", IpAddress = "10.0.0.1", Username = "admin", OccurredAtUtc = Occurred, CorrelationId = "c1" },
            new AuthEventDto { Id = 0, Domain = "Auth", EventType = "AssignRole", EntityType = "roles", EntityId = 0, UserId = 0, OccurredAtUtc = Occurred, ReceivedAtUtc = default, Payload = "p1", CorrelationId = "c1", Action = "AssignRole", Resource = "roles", IpAddress = "10.0.0.1", Username = "admin" });
        yield return new TestCaseData(
            new CustomerEventOccurredEvent { EventType = "CustomerCreated", EntityType = "Customer", EntityId = 21, UserId = 2, OccurredAtUtc = Occurred, Payload = "p2", CorrelationId = "c2", CustomerName = "Acme", CustomerCode = "CUST-1" },
            new CustomerEventDto { Id = 0, Domain = "Customers", EventType = "CustomerCreated", EntityType = "Customer", EntityId = 21, UserId = 2, OccurredAtUtc = Occurred, ReceivedAtUtc = default, Payload = "p2", CorrelationId = "c2", CustomerName = "Acme", CustomerCode = "CUST-1" });
        yield return new TestCaseData(
            new FulfillmentEventOccurredEvent { EventType = "ShipmentCreated", EntityType = "Shipment", EntityId = 31, UserId = 3, OccurredAtUtc = Occurred, Payload = "p3", CorrelationId = "c3", CustomerName = "Acme", DocumentNumber = "SH-1" },
            new FulfillmentEventDto { Id = 0, Domain = "Fulfillment", EventType = "ShipmentCreated", EntityType = "Shipment", EntityId = 31, UserId = 3, OccurredAtUtc = Occurred, ReceivedAtUtc = default, Payload = "p3", CorrelationId = "c3", CustomerName = "Acme", DocumentNumber = "SH-1" });
        yield return new TestCaseData(
            new InventoryEventOccurredEvent { EventType = "TransferCompleted", EntityType = "WarehouseTransfer", EntityId = 41, UserId = 4, OccurredAtUtc = Occurred, Payload = "p4", CorrelationId = "c4", WarehouseName = "Plovdiv", ProductInfo = "PROD-1" },
            new InventoryEventDto { Id = 0, Domain = "Inventory", EventType = "TransferCompleted", EntityType = "WarehouseTransfer", EntityId = 41, UserId = 4, OccurredAtUtc = Occurred, ReceivedAtUtc = default, Payload = "p4", CorrelationId = "c4", WarehouseName = "Plovdiv", ProductInfo = "PROD-1" });
        yield return new TestCaseData(
            new ProductionEventOccurredEvent { EventType = "MaterialConsumed", EntityType = "MaterialConsumption", EntityId = 51, UserId = 5, OccurredAtUtc = Occurred, Payload = "p5", CorrelationId = "c5", MoNumber = "MO-1", WorkCenterName = "Assembly" },
            new ProductionEventDto { Id = 0, Domain = "Production", EventType = "MaterialConsumed", EntityType = "MaterialConsumption", EntityId = 51, UserId = 5, OccurredAtUtc = Occurred, ReceivedAtUtc = default, Payload = "p5", CorrelationId = "c5", MoNumber = "MO-1", WorkCenterName = "Assembly" });
        yield return new TestCaseData(
            new PurchaseEventOccurredEvent { EventType = "PurchaseOrderCreated", EntityType = "PurchaseOrder", EntityId = 61, UserId = 6, OccurredAtUtc = Occurred, Payload = "p6", CorrelationId = "c6", SupplierName = "Globex", DocumentNumber = "PO-1" },
            new PurchaseEventDto { Id = 0, Domain = "Purchasing", EventType = "PurchaseOrderCreated", EntityType = "PurchaseOrder", EntityId = 61, UserId = 6, OccurredAtUtc = Occurred, ReceivedAtUtc = default, Payload = "p6", CorrelationId = "c6", SupplierName = "Globex", DocumentNumber = "PO-1" });
        yield return new TestCaseData(
            new QualityEventOccurredEvent { EventType = "QualityHoldPlaced", EntityType = "QualityHold", EntityId = 71, UserId = 7, OccurredAtUtc = Occurred, Payload = "p7", CorrelationId = "c7", InspectionOrderNumber = "QI-1", QualityTestCode = "QT-1" },
            new QualityEventDto { Id = 0, Domain = "Quality", EventType = "QualityHoldPlaced", EntityType = "QualityHold", EntityId = 71, UserId = 7, OccurredAtUtc = Occurred, ReceivedAtUtc = default, Payload = "p7", CorrelationId = "c7", InspectionOrderNumber = "QI-1", QualityTestCode = "QT-1" });
    }

    [TestCaseSource(nameof(EventsOfEachDomain))]
    public async Task Consume_EventOfEachDomain_IsReadBackWithItsFields<TEvent>(TEvent message, OperationsEventDto expected)
        where TEvent : class
    {
        // Arrange
        OperationsEventConsumer<TEvent> sut = new(_context, Mock.Of<ILogger<OperationsEventConsumer<TEvent>>>());
        IMapper mapper = new MapperConfiguration(cfg => cfg.AddProfile<EventLogMappingProfile>()).CreateMapper();
        EventQueryService queryService = new(_context, mapper);

        // Act
        await sut.Consume(Mock.Of<ConsumeContext<TEvent>>(c => c.Message == message));

        // Assert
        long id = await _context.OperationsEvents.Select(e => e.Id).SingleAsync();
        Result<OperationsEventDto> result = await queryService.GetByIdAsync(id, CancellationToken.None);
        OperationsEventDto actual = result.Value! with { Id = expected.Id, ReceivedAtUtc = expected.ReceivedAtUtc };
        actual.Should().Be(expected);
    }

    [Test]
    public async Task Consume_SaveFails_LogsPayloadAndDoesNotThrow()
    {
        // Arrange
        Mock<ILogger<OperationsEventConsumer<QualityEventOccurredEvent>>> mockLogger = new();
        OperationsEventConsumer<QualityEventOccurredEvent> sut = new(_context, mockLogger.Object);
        QualityEventOccurredEvent message = new()
        {
            EventType = "QualityHoldPlaced",
            EntityType = "QualityHold",
            EntityId = 71,
            UserId = 7,
            OccurredAtUtc = Occurred,
            Payload = "{\"holdNumber\":\"QH-1\"}"
        };
        _context.SavingChanges += (_, _) => throw new DbUpdateException("CorrelationId is too long");

        // Act
        await sut.Consume(Mock.Of<ConsumeContext<QualityEventOccurredEvent>>(c => c.Message == message));

        // Assert
        mockLogger.Verify(
            l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) => state.ToString()!.Contains(message.Payload)),
                It.IsAny<DbUpdateException>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
