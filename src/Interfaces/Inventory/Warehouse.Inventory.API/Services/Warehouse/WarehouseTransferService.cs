using AutoMapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Warehouse.Common.Enums;
using Warehouse.Common.Models;
using Warehouse.GenericFiltering;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Infrastructure.Services;
using Warehouse.Inventory.API.Interfaces.Warehouse;
using Warehouse.Inventory.API.Services.Stock;
using Warehouse.Inventory.DBModel;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Inventory;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Inventory.API.Services.Warehouse;

/// <summary>
/// Implements warehouse transfer operations: create, complete, cancel, get, and search.
/// <para>See <see cref="IWarehouseTransferService"/>.</para>
/// </summary>
public sealed class WarehouseTransferService : BaseEntityService<InventoryDbContext>, IWarehouseTransferService
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public WarehouseTransferService(
        InventoryDbContext context,
        IMapper mapper,
        IPublishEndpoint publishEndpoint,
        ICorrelationIdAccessor correlationIdAccessor)
        : base(context, mapper)
    {
        _publishEndpoint = publishEndpoint;
        _correlationIdAccessor = correlationIdAccessor;
    }

    /// <inheritdoc />
    public async Task<Result<WarehouseTransferDetailDto>> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        WarehouseTransfer? transfer = await GetTransferWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);

        if (transfer is null)
            return Result<WarehouseTransferDetailDto>.Failure("TRANSFER_NOT_FOUND", "Warehouse transfer not found.", 404);

        WarehouseTransferDetailDto dto = Mapper.Map<WarehouseTransferDetailDto>(transfer);
        return Result<WarehouseTransferDetailDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<PaginatedResponse<WarehouseTransferDto>>> SearchAsync(
        SearchTransfersRequest request,
        CancellationToken cancellationToken)
    {
        IQueryable<WarehouseTransfer> query = BuildSearchQuery(request);

        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        List<WarehouseTransfer> items = await query
            .OrderByDescending(t => t.CreatedAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<WarehouseTransferDto> dtos = Mapper.Map<IReadOnlyList<WarehouseTransferDto>>(items);

        PaginatedResponse<WarehouseTransferDto> response = new()
        {
            Items = dtos,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        return Result<PaginatedResponse<WarehouseTransferDto>>.Success(response);
    }

    /// <inheritdoc />
    public async Task<Result<WarehouseTransferDetailDto>> CreateAsync(
        CreateTransferRequest request,
        int userId,
        CancellationToken cancellationToken)
    {
        if (request.SourceWarehouseId == request.DestinationWarehouseId)
            return Result<WarehouseTransferDetailDto>.Failure("TRANSFER_SAME_WAREHOUSE", "Source and destination warehouses must be different.", 400);

        WarehouseTransfer transfer = new()
        {
            SourceWarehouseId = request.SourceWarehouseId,
            DestinationWarehouseId = request.DestinationWarehouseId,
            Status = nameof(TransferStatus.Draft),
            Notes = request.Notes,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };

        foreach (CreateTransferLineRequest lineReq in request.Lines)
        {
            transfer.Lines.Add(new WarehouseTransferLine
            {
                ProductId = lineReq.ProductId,
                Quantity = lineReq.Quantity,
                SourceLocationId = lineReq.SourceLocationId,
                DestinationLocationId = lineReq.DestinationLocationId
            });
        }

        Context.WarehouseTransfers.Add(transfer);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        WarehouseTransfer? created = await GetTransferWithDetailsAsync(transfer.Id, cancellationToken).ConfigureAwait(false);
        WarehouseTransferDetailDto dto = Mapper.Map<WarehouseTransferDetailDto>(created!);
        return Result<WarehouseTransferDetailDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<WarehouseTransferDetailDto>> CompleteAsync(
        int id,
        CompleteTransferRequest request,
        int userId,
        CancellationToken cancellationToken)
    {
        WarehouseTransfer? transfer = await GetTransferWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);

        if (transfer is null)
            return Result<WarehouseTransferDetailDto>.Failure("TRANSFER_NOT_FOUND", "Warehouse transfer not found.", 404);

        if (transfer.Status != nameof(TransferStatus.Draft))
            return Result<WarehouseTransferDetailDto>.Failure("TRANSFER_NOT_DRAFT", "Only draft transfers can be completed.", 409);

        await using IDbContextTransaction transaction = await Context.Database
            .BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        Result? stockValidation = await ApplyTransferLinesToStockAsync(transfer, userId, cancellationToken).ConfigureAwait(false);
        if (stockValidation is not null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result<WarehouseTransferDetailDto>.Failure(stockValidation.ErrorCode!, stockValidation.ErrorMessage!, stockValidation.StatusCode!.Value);
        }

        transfer.Status = nameof(TransferStatus.Completed);
        transfer.CompletedAtUtc = DateTime.UtcNow;
        transfer.CompletedByUserId = userId;

        if (!string.IsNullOrWhiteSpace(request.Notes))
            transfer.Notes = $"{transfer.Notes}\n[Completion] {request.Notes}".Trim();

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        await _publishEndpoint.PublishWithCorrelationAsync(new WarehouseTransferCompletedEvent
        {
            TransferId = transfer.Id,
            SourceWarehouseId = transfer.SourceWarehouseId,
            DestinationWarehouseId = transfer.DestinationWarehouseId,
            CompletedByUserId = userId,
            CompletedAt = transfer.CompletedAtUtc!.Value
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);

        await _publishEndpoint.PublishWithCorrelationAsync(new InventoryEventOccurredEvent
        {
            EventType = "TransferCompleted",
            EntityType = "WarehouseTransfer",
            EntityId = transfer.Id,
            UserId = userId,
            OccurredAtUtc = transfer.CompletedAtUtc!.Value
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);

        WarehouseTransferDetailDto dto = Mapper.Map<WarehouseTransferDetailDto>(transfer);
        return Result<WarehouseTransferDetailDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result> CancelAsync(int id, CancellationToken cancellationToken)
    {
        WarehouseTransfer? transfer = await Context.WarehouseTransfers
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            .ConfigureAwait(false);

        if (transfer is null)
            return Result.Failure("TRANSFER_NOT_FOUND", "Warehouse transfer not found.", 404);

        if (transfer.Status != nameof(TransferStatus.Draft))
            return Result.Failure("TRANSFER_NOT_DRAFT", "Only draft transfers can be cancelled.", 409);

        transfer.Status = nameof(TransferStatus.Cancelled);

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    /// <summary>
    /// Applies each transfer line by moving stock between warehouses.
    /// Returns a failure result if any source stock level is insufficient.
    /// </summary>
    private async Task<Result?> ApplyTransferLinesToStockAsync(
        WarehouseTransfer transfer,
        int userId,
        CancellationToken cancellationToken)
    {
        foreach (WarehouseTransferLine line in transfer.Lines)
        {
            Result? lineResult = await AdjustStockForTransferLineAsync(transfer, line, userId, cancellationToken).ConfigureAwait(false);
            if (lineResult is not null)
                return lineResult;
        }

        return null;
    }

    /// <summary>
    /// Moves a line's quantity batch by batch and records the movements, or returns a failure if the source place holds too little.
    /// </summary>
    private async Task<Result?> AdjustStockForTransferLineAsync(
        WarehouseTransfer transfer,
        WarehouseTransferLine line,
        int userId,
        CancellationToken cancellationToken)
    {
        List<StockLevel> sourceRows = await Context.LoadStockRowsAsync(
            line.ProductId, transfer.SourceWarehouseId, line.SourceLocationId, cancellationToken).ConfigureAwait(false);

        if (sourceRows.Sum(row => row.QuantityOnHand) < line.Quantity)
            return Result.Failure("INSUFFICIENT_STOCK", "Insufficient stock at source for transfer.", 409);

        List<StockLevel> destinationRows = await Context.LoadStockRowsAsync(
            line.ProductId, transfer.DestinationWarehouseId, line.DestinationLocationId, cancellationToken).ConfigureAwait(false);

        Dictionary<StockLevel, decimal> changes = sourceRows
            .Where(row => row.QuantityOnHand > 0)
            .ToList()
            .SplitDifference(-line.Quantity, DateOnly.FromDateTime(DateTime.UtcNow));

        foreach ((StockLevel source, decimal change) in changes)
        {
            StockLevel destination = FindOrAddDestinationRow(destinationRows, transfer, line, source.BatchId);

            source.QuantityOnHand += change;
            source.ModifiedAtUtc = DateTime.UtcNow;
            destination.QuantityOnHand -= change;
            destination.ModifiedAtUtc = DateTime.UtcNow;

            Context.StockMovements.Add(CreateTransferMovement(source, transfer.Id, userId, change));
            Context.StockMovements.Add(CreateTransferMovement(destination, transfer.Id, userId, -change));
        }

        return null;
    }

    /// <summary>
    /// Creates a transfer movement for the place and batch of a stock row.
    /// </summary>
    private static StockMovement CreateTransferMovement(StockLevel row, int transferId, int userId, decimal quantity)
    {
        return new StockMovement
        {
            ProductId = row.ProductId,
            WarehouseId = row.WarehouseId,
            LocationId = row.LocationId,
            BatchId = row.BatchId,
            Quantity = quantity,
            ReasonCode = StockMovementReason.Transfer,
            ReferenceType = StockMovementReferenceType.WarehouseTransfer,
            ReferenceId = transferId,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };
    }

    /// <summary>
    /// Finds the destination row of a batch or adds an empty one.
    /// </summary>
    private StockLevel FindOrAddDestinationRow(
        List<StockLevel> rows,
        WarehouseTransfer transfer,
        WarehouseTransferLine line,
        int? batchId)
    {
        StockLevel? row = rows.FirstOrDefault(r => r.BatchId == batchId);
        if (row is not null)
            return row;

        row = new StockLevel
        {
            ProductId = line.ProductId,
            WarehouseId = transfer.DestinationWarehouseId,
            LocationId = line.DestinationLocationId,
            BatchId = batchId,
            QuantityOnHand = 0,
            QuantityReserved = 0
        };
        Context.StockLevels.Add(row);
        rows.Add(row);
        return row;
    }

    /// <summary>
    /// Loads a transfer with source/destination warehouses and lines.
    /// </summary>
    private async Task<WarehouseTransfer?> GetTransferWithDetailsAsync(int id, CancellationToken cancellationToken)
    {
        return await Context.WarehouseTransfers
            .Include(t => t.SourceWarehouse)
            .Include(t => t.DestinationWarehouse)
            .Include(t => t.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Builds the search query with optional filters.
    /// </summary>
    private IQueryable<WarehouseTransfer> BuildSearchQuery(SearchTransfersRequest request)
    {
        IQueryable<WarehouseTransfer> query = Context.WarehouseTransfers
            .AsNoTracking()
            .Include(t => t.SourceWarehouse)
            .Include(t => t.DestinationWarehouse);

        if (request.SourceWarehouseId.HasValue)
            query = query.Where(t => t.SourceWarehouseId == request.SourceWarehouseId.Value);

        if (request.DestinationWarehouseId.HasValue)
            query = query.Where(t => t.DestinationWarehouseId == request.DestinationWarehouseId.Value);

        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(t => t.Status == request.Status);

        if (request.DateFrom.HasValue)
            query = query.Where(t => t.CreatedAtUtc >= request.DateFrom.Value);

        if (request.DateTo.HasValue)
            query = query.Where(t => t.CreatedAtUtc <= request.DateTo.Value);

        query = query.ApplyFilter(request.Filter);

        return query;
    }
}
