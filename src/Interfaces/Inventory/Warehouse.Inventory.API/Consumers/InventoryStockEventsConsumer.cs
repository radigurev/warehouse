using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.Logging;
using Warehouse.Common.Enums;
using Warehouse.Infrastructure.Sequences;
using Warehouse.Inventory.API.Interfaces.Stock;
using Warehouse.Inventory.DBModel;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Inventory.API.Consumers;

/// <summary>
/// Applies shipments, returns and reservations published by Fulfillment and Purchasing to stock.
/// <para>Specification: SDD-INV-002 §2.6.</para>
/// </summary>
public sealed class InventoryStockEventsConsumer :
    IConsumer<ShipmentDispatchedEvent>,
    IConsumer<CustomerReturnReceivedEvent>,
    IConsumer<SupplierReturnCompletedEvent>,
    IConsumer<StockReservationRequestedEvent>,
    IConsumer<StockReservationReleasedEvent>
{
    private readonly InventoryDbContext _context;
    private readonly IStockMovementService _stockMovements;
    private readonly ISequenceGenerator _sequenceGenerator;
    private readonly ILogger<InventoryStockEventsConsumer> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public InventoryStockEventsConsumer(
        InventoryDbContext context,
        IStockMovementService stockMovements,
        ISequenceGenerator sequenceGenerator,
        ILogger<InventoryStockEventsConsumer> logger)
    {
        _context = context;
        _stockMovements = stockMovements;
        _sequenceGenerator = sequenceGenerator;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<ShipmentDispatchedEvent> context)
    {
        ShipmentDispatchedEvent evt = context.Message;
        string source = $"Shipment:{evt.ShipmentId}";
        using IDisposable? scope = StartAttempt(evt);

        if (await IsBookedAsync(source, context.CancellationToken).ConfigureAwait(false))
            return;

        List<StockReservation> reservations = await _context.StockReservations
            .Include(r => r.StockLevel)
            .Where(r => r.SalesOrderId == evt.SalesOrderId && r.Quantity > 0)
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false);

        foreach (StockReservation reservation in reservations)
            Release(reservation, reservation.Quantity);

        List<(StockLevel Row, decimal Quantity)> changes = [];
        foreach (ShipmentDispatchedLine line in evt.Lines)
        {
            StockLevel wanted = new() { ProductId = line.ProductId, WarehouseId = evt.WarehouseId, LocationId = line.LocationId, BatchId = line.BatchId };
            changes.AddRange(await TakeAsync(wanted, line.Quantity, context.CancellationToken).ConfigureAwait(false));
        }

        await SaveMovementsAsync(source, changes, () => new StockMovement
        {
            ReasonCode = StockMovementReason.Shipment,
            ReferenceType = StockMovementReferenceType.SalesOrder,
            ReferenceId = evt.SalesOrderId,
            ReferenceNumber = evt.SalesOrderNumber,
            Notes = $"Auto-created from shipment {evt.ShipmentNumber}",
            CreatedAtUtc = evt.DispatchedAtUtc,
            CreatedByUserId = evt.DispatchedByUserId
        }, context.CancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<CustomerReturnReceivedEvent> context)
    {
        CustomerReturnReceivedEvent evt = context.Message;
        string source = $"CustomerReturn:{evt.CustomerReturnId}";
        using IDisposable? scope = StartAttempt(evt);

        if (await IsBookedAsync(source, context.CancellationToken).ConfigureAwait(false))
            return;

        List<(StockLevel Row, decimal Quantity)> changes = [];
        foreach (CustomerReturnReceivedLine line in evt.Lines)
        {
            StockLevel row = await GetReturnRowAsync(line, evt.ReceivedByUserId, context.CancellationToken).ConfigureAwait(false);
            row.QuantityOnHand += line.Quantity;
            changes.Add((row, line.Quantity));
        }

        await SaveMovementsAsync(source, changes, () => new StockMovement
        {
            ReasonCode = StockMovementReason.CustomerReturn,
            ReferenceType = StockMovementReferenceType.SalesOrder,
            ReferenceId = evt.SalesOrderId,
            ReferenceNumber = evt.CustomerReturnNumber,
            CreatedAtUtc = evt.ReceivedAtUtc,
            CreatedByUserId = evt.ReceivedByUserId
        }, context.CancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<SupplierReturnCompletedEvent> context)
    {
        SupplierReturnCompletedEvent evt = context.Message;
        string source = $"SupplierReturn:{evt.SupplierReturnId}";
        using IDisposable? scope = StartAttempt(evt);

        if (await IsBookedAsync(source, context.CancellationToken).ConfigureAwait(false))
            return;

        List<(StockLevel Row, decimal Quantity)> changes = [];
        foreach (SupplierReturnCompletedLine line in evt.Lines)
        {
            StockLevel wanted = new() { ProductId = line.ProductId, WarehouseId = line.WarehouseId, LocationId = line.LocationId, BatchId = line.BatchId };
            changes.AddRange(await TakeAsync(wanted, line.Quantity, context.CancellationToken).ConfigureAwait(false));
        }

        await SaveMovementsAsync(source, changes, () => new StockMovement
        {
            ReasonCode = StockMovementReason.SupplierReturn,
            ReferenceType = StockMovementReferenceType.PurchaseOrder,
            ReferenceNumber = evt.SupplierReturnNumber,
            CreatedAtUtc = evt.ConfirmedAtUtc,
            CreatedByUserId = evt.ConfirmedByUserId
        }, context.CancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<StockReservationRequestedEvent> context)
    {
        StockReservationRequestedEvent evt = context.Message;
        using IDisposable? scope = StartAttempt(evt);

        if (await IsShippedAsync(evt.SalesOrderId, context.CancellationToken).ConfigureAwait(false))
            return;

        foreach (StockReservationLine line in evt.Lines)
        {
            bool isRecorded = await _context.StockReservations
                .AnyAsync(r => r.PickListLineId == line.PickListLineId, context.CancellationToken)
                .ConfigureAwait(false);
            if (isRecorded)
                continue;

            StockLevel wanted = new() { ProductId = line.ProductId, WarehouseId = line.WarehouseId, LocationId = line.LocationId };
            List<(StockLevel Row, decimal Quantity)> shares = await AllocateAsync(
                wanted, line.Quantity, row => row.QuantityOnHand - row.QuantityReserved, context.CancellationToken).ConfigureAwait(false);

            foreach ((StockLevel row, decimal quantity) in shares)
            {
                row.QuantityReserved += quantity;
                _context.StockReservations.Add(new StockReservation
                {
                    StockLevel = row,
                    SalesOrderId = evt.SalesOrderId,
                    PickListLineId = line.PickListLineId,
                    Quantity = quantity,
                    CreatedAtUtc = DateTime.UtcNow
                });
            }
        }

        await SaveAsync(context.CancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<StockReservationReleasedEvent> context)
    {
        StockReservationReleasedEvent evt = context.Message;
        using IDisposable? scope = StartAttempt(evt);

        foreach (StockReservationLine line in evt.Lines)
        {
            List<StockReservation> reservations = await _context.StockReservations
                .Include(r => r.StockLevel)
                .Where(r => r.PickListLineId == line.PickListLineId && r.ReleasedAtUtc == null)
                .OrderByDescending(r => r.Id)
                .ToListAsync(context.CancellationToken)
                .ConfigureAwait(false);

            decimal left = line.Quantity;
            foreach (StockReservation reservation in reservations)
            {
                decimal quantity = Math.Min(left, reservation.Quantity);
                Release(reservation, quantity);
                left -= quantity;
            }
        }

        await SaveAsync(context.CancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Drops what a failed attempt left in the context and opens the log scope of the event.
    /// </summary>
    private IDisposable? StartAttempt(ICorrelatedEvent evt)
    {
        _context.ChangeTracker.Clear();
        return _logger.BeginScope(new Dictionary<string, object?> { ["CorrelationId"] = evt.CorrelationId });
    }

    /// <summary>
    /// Checks whether the first movement of the source event already exists.
    /// </summary>
    private async Task<bool> IsBookedAsync(string source, CancellationToken cancellationToken)
    {
        string firstMovement = $"{source}:1";
        bool isBooked = await _context.StockMovements
            .AnyAsync(m => m.SourceEventId == firstMovement, cancellationToken)
            .ConfigureAwait(false);

        if (isBooked)
            _logger.LogInformation("Duplicate stock event ignored: Source={Source}", source);

        return isBooked;
    }

    /// <summary>
    /// Checks whether a shipment of the sales order is already booked.
    /// </summary>
    private async Task<bool> IsShippedAsync(int salesOrderId, CancellationToken cancellationToken)
    {
        bool isShipped = await _context.StockMovements
            .AnyAsync(m => m.ReasonCode == StockMovementReason.Shipment
                && m.ReferenceType == StockMovementReferenceType.SalesOrder
                && m.ReferenceId == salesOrderId, cancellationToken)
            .ConfigureAwait(false);

        if (isShipped)
            _logger.LogInformation("Reservation of a shipped sales order ignored: SalesOrder={SalesOrderId}", salesOrderId);

        return isShipped;
    }

    /// <summary>
    /// Loads the product's stock rows in the warehouse, including rows this event has changed or added.
    /// </summary>
    private async Task<IEnumerable<StockLevel>> LoadRowsAsync(StockLevel wanted, CancellationToken cancellationToken)
    {
        await _context.StockLevels
            .Include(s => s.Batch)
            .Where(s => s.ProductId == wanted.ProductId && s.WarehouseId == wanted.WarehouseId)
            .LoadAsync(cancellationToken)
            .ConfigureAwait(false);

        return _context.StockLevels.Local
            .Where(s => s.ProductId == wanted.ProductId && s.WarehouseId == wanted.WarehouseId);
    }

    /// <summary>
    /// Splits a quantity over the matching stock rows, earliest expiry first and expired batches last.
    /// </summary>
    private async Task<List<(StockLevel Row, decimal Quantity)>> AllocateAsync(
        StockLevel wanted,
        decimal quantity,
        Func<StockLevel, decimal> free,
        CancellationToken cancellationToken)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        IEnumerable<StockLevel> stock = await LoadRowsAsync(wanted, cancellationToken).ConfigureAwait(false);
        List<StockLevel> rows = stock
            .Where(row => wanted.LocationId is null || row.LocationId == wanted.LocationId)
            .Where(row => wanted.BatchId is null || row.BatchId == wanted.BatchId)
            .OrderBy(row => row.Batch?.ExpiryDate < today)
            .ThenBy(row => row.Batch?.ExpiryDate ?? DateOnly.MaxValue)
            .ThenBy(row => row.Id == 0 ? int.MaxValue : row.Id)
            .ToList();

        if (rows.Count == 0)
        {
            _context.StockLevels.Add(wanted);
            rows.Add(wanted);
        }

        List<(StockLevel Row, decimal Quantity)> shares = [];
        decimal left = quantity;
        foreach (StockLevel row in rows)
        {
            decimal share = row == rows[^1] ? left : Math.Min(left, Math.Max(free(row), 0m));
            if (share == 0m)
                continue;

            shares.Add((row, share));
            left -= share;
        }

        return shares;
    }

    /// <summary>
    /// Lowers the quantity on hand and returns the change of each stock row.
    /// </summary>
    private async Task<List<(StockLevel Row, decimal Quantity)>> TakeAsync(
        StockLevel wanted,
        decimal quantity,
        CancellationToken cancellationToken)
    {
        List<(StockLevel Row, decimal Quantity)> changes = [];
        foreach ((StockLevel row, decimal share) in await AllocateAsync(wanted, quantity, row => row.QuantityOnHand, cancellationToken).ConfigureAwait(false))
        {
            row.QuantityOnHand -= share;
            changes.Add((row, -share));
        }

        return changes;
    }

    /// <summary>
    /// Returns the stock row that receives a returned line, on a new batch when the product requires one.
    /// </summary>
    private async Task<StockLevel> GetReturnRowAsync(CustomerReturnReceivedLine line, int userId, CancellationToken cancellationToken)
    {
        StockLevel wanted = new() { ProductId = line.ProductId, WarehouseId = line.WarehouseId, LocationId = line.LocationId, BatchId = line.BatchId };
        Product product = await _context.Products
            .AsNoTracking()
            .FirstAsync(p => p.Id == line.ProductId, cancellationToken)
            .ConfigureAwait(false);

        if (line.BatchId is null && product.RequiresBatchTracking)
        {
            wanted.Batch = new Batch
            {
                ProductId = line.ProductId,
                BatchNumber = await _sequenceGenerator.NextBatchNumberAsync(product.Code, cancellationToken).ConfigureAwait(false),
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = userId
            };
        }
        else
        {
            IEnumerable<StockLevel> stock = await LoadRowsAsync(wanted, cancellationToken).ConfigureAwait(false);
            StockLevel? existing = stock.FirstOrDefault(row => row.LocationId == line.LocationId && row.BatchId == line.BatchId);
            if (existing is not null)
                return existing;
        }

        _context.StockLevels.Add(wanted);
        return wanted;
    }

    /// <summary>
    /// Releases part of a reservation from the stock row that holds it.
    /// </summary>
    private static void Release(StockReservation reservation, decimal quantity)
    {
        reservation.Quantity -= quantity;
        reservation.StockLevel.QuantityReserved -= quantity;
        reservation.ReleasedAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// Saves one movement per stock change, publishes them and warns about stock left below zero.
    /// </summary>
    private async Task SaveMovementsAsync(
        string source,
        List<(StockLevel Row, decimal Quantity)> changes,
        Func<StockMovement> newMovement,
        CancellationToken cancellationToken)
    {
        List<StockMovement> movements = [];
        foreach ((StockLevel row, decimal quantity) in changes)
        {
            StockMovement movement = newMovement();
            movement.ProductId = row.ProductId;
            movement.WarehouseId = row.WarehouseId;
            movement.LocationId = row.LocationId;
            movement.BatchId = row.BatchId;
            movement.Batch = row.Batch;
            movement.Quantity = quantity;
            movement.SourceEventId = $"{source}:{movements.Count + 1}";
            movements.Add(movement);
        }

        _context.StockMovements.AddRange(movements);
        await SaveAsync(cancellationToken).ConfigureAwait(false);

        foreach (StockMovement movement in movements)
            await _stockMovements.PublishRecordedAsync(movement, cancellationToken).ConfigureAwait(false);

        foreach (StockLevel row in changes.Where(c => c.Quantity < 0m && c.Row.QuantityOnHand < 0m).Select(c => c.Row).Distinct())
        {
            _logger.LogWarning(
                "Negative on-hand after {Source}: Product={ProductId}, Warehouse={WarehouseId}, Location={LocationId}, Batch={BatchId}, QuantityOnHand={QuantityOnHand}",
                source, row.ProductId, row.WarehouseId, row.LocationId, row.BatchId, row.QuantityOnHand);
        }
    }

    /// <summary>
    /// Stamps the changed stock rows and saves everything the event changed together.
    /// </summary>
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        foreach (EntityEntry<StockLevel> entry in _context.ChangeTracker.Entries<StockLevel>().Where(e => e.State == EntityState.Modified))
            entry.Entity.ModifiedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
