using AutoMapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Infrastructure.Sequences;
using Warehouse.Infrastructure.Services;
using Warehouse.Production.API.Constants;
using Warehouse.Production.API.Interfaces;
using Warehouse.Production.DBModel;
using Warehouse.Production.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Services;

/// <summary>
/// Implements production order lifecycle operations: create, edit, transition, line management.
/// </summary>
public sealed class ProductionOrderService : BaseEntityService<ProductionDbContext>, IProductionOrderService
{
    private readonly IInventoryClient _inventoryClient;
    private readonly ISequenceGenerator _sequenceGenerator;
    private readonly IProductionEventService _eventService;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public ProductionOrderService(
        ProductionDbContext context,
        IMapper mapper,
        IInventoryClient inventoryClient,
        ISequenceGenerator sequenceGenerator,
        IProductionEventService eventService,
        IPublishEndpoint publishEndpoint,
        ICorrelationIdAccessor correlationIdAccessor)
        : base(context, mapper)
    {
        _inventoryClient = inventoryClient;
        _sequenceGenerator = sequenceGenerator;
        _eventService = eventService;
        _publishEndpoint = publishEndpoint;
        _correlationIdAccessor = correlationIdAccessor;
    }

    /// <inheritdoc />
    public async Task<Result<ProductionOrderDetailDto>> CreateAsync(CreateProductionOrderRequest request, int userId, CancellationToken cancellationToken)
    {
        Result<ProductDetailDto> productResult = await _inventoryClient.GetProductByIdAsync(request.ParentProductId, cancellationToken).ConfigureAwait(false);
        if (!productResult.IsSuccess)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.InvalidOutputProduct, productResult.ErrorMessage!, productResult.StatusCode!.Value);
        if (!productResult.Value!.IsActive)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.InvalidOutputProduct, "The parent product is inactive.", 400);

        Result<BomDetailDto> bomResult = await _inventoryClient.GetBomByIdAsync(request.BomId, cancellationToken).ConfigureAwait(false);
        if (!bomResult.IsSuccess)
            return Result<ProductionOrderDetailDto>.Failure(bomResult.ErrorCode!, bomResult.ErrorMessage!, bomResult.StatusCode!.Value);

        BomDetailDto bom = bomResult.Value!;
        if (bom.ParentProductId != request.ParentProductId)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.InvalidBom, "The BOM's parent product does not match the production order's parent product.", 400);

        Result<WarehouseDetailDto> warehouseResult = await _inventoryClient.GetWarehouseByIdAsync(request.DestinationWarehouseId, cancellationToken).ConfigureAwait(false);
        if (!warehouseResult.IsSuccess)
            return Result<ProductionOrderDetailDto>.Failure(warehouseResult.ErrorCode!, warehouseResult.ErrorMessage!, warehouseResult.StatusCode!.Value);

        WorkCenter? workCenter = await Context.WorkCenters.FirstOrDefaultAsync(w => w.Id == request.WorkCenterId && w.IsActive, cancellationToken).ConfigureAwait(false);
        if (workCenter is null)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.WorkCenterNotFound, "Work center not found or inactive.", 400);

        string moNumber = await _sequenceGenerator.NextAsync("MO", cancellationToken).ConfigureAwait(false);

        ProductionOrder order = BuildOrder(request, moNumber, userId);
        PopulateLinesFromBom(order, request, bom);

        Context.ProductionOrders.Add(order);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.ProductionOrderCreated,
            ProductionEntityTypes.ProductionOrder,
            order.Id,
            userId,
            null,
            cancellationToken,
            moNumber: order.MoNumber,
            workCenterName: workCenter.Name).ConfigureAwait(false);

        return await GetByIdAsync(order.Id, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Result<ProductionOrderDetailDto>> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await LoadOrderWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);

        ProductionOrderDetailDto dto = Mapper.Map<ProductionOrderDetailDto>(order);
        return Result<ProductionOrderDetailDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<PaginatedResponse<ProductionOrderDto>>> SearchAsync(SearchProductionOrdersRequest request, CancellationToken cancellationToken)
    {
        IQueryable<ProductionOrder> query = BuildSearchQuery(request);
        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        query = ApplySorting(query, request.SortBy, request.SortDescending);

        List<ProductionOrder> items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        IReadOnlyList<ProductionOrderDto> dtos = Mapper.Map<IReadOnlyList<ProductionOrderDto>>(items);
        PaginatedResponse<ProductionOrderDto> response = new()
        {
            Items = dtos, Page = request.Page, PageSize = request.PageSize, TotalCount = totalCount
        };
        return Result<PaginatedResponse<ProductionOrderDto>>.Success(response);
    }

    /// <inheritdoc />
    public async Task<Result<ProductionOrderDetailDto>> UpdateHeaderAsync(int id, UpdateProductionOrderHeaderRequest request, int userId, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await LoadOrderWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);
        if (order.Status != ProductionOrderStatus.Draft)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.MoNotEditable, "Production order can only be edited in Draft status.", 409);

        if (request.DestinationWarehouseId != order.DestinationWarehouseId)
        {
            Result<WarehouseDetailDto> warehouseResult = await _inventoryClient.GetWarehouseByIdAsync(request.DestinationWarehouseId, cancellationToken).ConfigureAwait(false);
            if (!warehouseResult.IsSuccess)
                return Result<ProductionOrderDetailDto>.Failure(warehouseResult.ErrorCode!, warehouseResult.ErrorMessage!, warehouseResult.StatusCode!.Value);
        }

        if (request.WorkCenterId != order.WorkCenterId)
        {
            WorkCenter? workCenter = await Context.WorkCenters.FirstOrDefaultAsync(w => w.Id == request.WorkCenterId && w.IsActive, cancellationToken).ConfigureAwait(false);
            if (workCenter is null)
                return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.WorkCenterNotFound, "Work center not found or inactive.", 400);
        }

        decimal oldQty = order.PlannedOutputQuantity;
        order.PlannedOutputQuantity = request.PlannedOutputQuantity;
        order.WorkCenterId = request.WorkCenterId;
        order.DestinationWarehouseId = request.DestinationWarehouseId;
        order.PlannedStartDate = request.PlannedStartDate;
        order.PlannedEndDate = request.PlannedEndDate;
        order.Notes = request.Notes;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;

        if (oldQty > 0 && oldQty != request.PlannedOutputQuantity)
        {
            decimal ratio = request.PlannedOutputQuantity / oldQty;
            foreach (ProductionOrderLine line in order.Lines)
                line.PlannedQuantity = decimal.Round(line.PlannedQuantity * ratio, 4);
        }

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        ProductionOrderDetailDto dto = Mapper.Map<ProductionOrderDetailDto>(order);
        return Result<ProductionOrderDetailDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<ProductionOrderLineDto>> AddLineAsync(int moId, CreateProductionOrderLineRequest request, int userId, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await Context.ProductionOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == moId, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<ProductionOrderLineDto>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);
        if (order.Status != ProductionOrderStatus.Draft)
            return Result<ProductionOrderLineDto>.Failure(ProductionErrorCodes.MoNotEditable, "Production order can only be edited in Draft status.", 409);

        bool duplicate = order.Lines.Any(l => l.LineKind == ProductionOrderLineKind.Input && l.ProductId == request.ProductId);
        if (duplicate)
            return Result<ProductionOrderLineDto>.Failure(ProductionErrorCodes.DuplicateMoLine, "This input product is already on the production order.", 409);

        ProductionOrderLine line = new()
        {
            ProductionOrderId = moId,
            LineKind = ProductionOrderLineKind.Input,
            ProductId = request.ProductId,
            PlannedQuantity = request.PlannedQuantity,
            ConsumedQuantity = 0m,
            ProducedQuantity = 0m,
            Notes = request.Notes
        };

        Context.ProductionOrderLines.Add(line);
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return MapToResult<ProductionOrderLine, ProductionOrderLineDto>(line);
    }

    /// <inheritdoc />
    public async Task<Result<ProductionOrderLineDto>> UpdateLineAsync(int moId, int lineId, UpdateProductionOrderLineRequest request, int userId, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await Context.ProductionOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == moId, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<ProductionOrderLineDto>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);
        if (order.Status != ProductionOrderStatus.Draft)
            return Result<ProductionOrderLineDto>.Failure(ProductionErrorCodes.MoNotEditable, "Production order can only be edited in Draft status.", 409);

        ProductionOrderLine? line = order.Lines.FirstOrDefault(l => l.Id == lineId);
        if (line is null)
            return Result<ProductionOrderLineDto>.Failure(ProductionErrorCodes.InvalidInputProduct, "Production order line not found.", 404);

        line.PlannedQuantity = request.PlannedQuantity;
        line.Notes = request.Notes;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return MapToResult<ProductionOrderLine, ProductionOrderLineDto>(line);
    }

    /// <inheritdoc />
    public async Task<Result> RemoveLineAsync(int moId, int lineId, int userId, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await Context.ProductionOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == moId, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);
        if (order.Status != ProductionOrderStatus.Draft)
            return Result.Failure(ProductionErrorCodes.MoNotEditable, "Production order can only be edited in Draft status.", 409);

        ProductionOrderLine? line = order.Lines.FirstOrDefault(l => l.Id == lineId);
        if (line is null)
            return Result.Failure(ProductionErrorCodes.InvalidInputProduct, "Production order line not found.", 404);
        if (line.LineKind == ProductionOrderLineKind.Output)
            return Result.Failure(ProductionErrorCodes.MoMustHaveOutputLines, "The output line cannot be removed from a production order.", 409);

        Context.ProductionOrderLines.Remove(line);
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<ProductionOrderDetailDto>> ReleaseAsync(int id, int userId, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await LoadOrderWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);
        if (order.Status != ProductionOrderStatus.Draft)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.InvalidMoStatusTransition, $"Cannot transition production order from {order.Status} to Released.", 409);

        bool hasInputs = order.Lines.Any(l => l.LineKind == ProductionOrderLineKind.Input);
        if (!hasInputs)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.MoMustHaveInputLines, "Production order must have at least one input line before release.", 409);

        int outputCount = order.Lines.Count(l => l.LineKind == ProductionOrderLineKind.Output);
        if (outputCount != 1)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.MoMustHaveOutputLines, "Production order must have exactly one output line.", 409);

        order.Status = ProductionOrderStatus.Released;
        order.ReleasedAtUtc = DateTime.UtcNow;
        order.ReleasedByUserId = userId;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.ProductionOrderReleased,
            ProductionEntityTypes.ProductionOrder,
            order.Id,
            userId,
            null,
            cancellationToken,
            moNumber: order.MoNumber,
            workCenterName: order.WorkCenter?.Name).ConfigureAwait(false);

        return Result<ProductionOrderDetailDto>.Success(Mapper.Map<ProductionOrderDetailDto>(order));
    }

    /// <inheritdoc />
    public async Task<Result<ProductionOrderDetailDto>> StartAsync(int id, int userId, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await LoadOrderWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);
        if (order.Status != ProductionOrderStatus.Released)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.InvalidMoStatusTransition, $"Cannot transition production order from {order.Status} to InProgress.", 409);

        order.Status = ProductionOrderStatus.InProgress;
        order.StartedAtUtc = DateTime.UtcNow;
        order.StartedByUserId = userId;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.ProductionOrderStarted,
            ProductionEntityTypes.ProductionOrder,
            order.Id,
            userId,
            null,
            cancellationToken,
            moNumber: order.MoNumber,
            workCenterName: order.WorkCenter?.Name).ConfigureAwait(false);

        return Result<ProductionOrderDetailDto>.Success(Mapper.Map<ProductionOrderDetailDto>(order));
    }

    /// <inheritdoc />
    public async Task<Result<ProductionOrderDetailDto>> CompleteAsync(int id, int userId, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await LoadOrderWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);
        if (order.Status != ProductionOrderStatus.InProgress)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.InvalidMoStatusTransition, $"Cannot transition production order from {order.Status} to Completed.", 409);

        ProductionOrderLine? outputLine = order.Lines.FirstOrDefault(l => l.LineKind == ProductionOrderLineKind.Output);
        decimal actualOutput = outputLine?.ProducedQuantity ?? 0m;

        order.Status = ProductionOrderStatus.Completed;
        order.CompletedAtUtc = DateTime.UtcNow;
        order.CompletedByUserId = userId;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await PublishProductionOrderCompletedAsync(order, actualOutput, userId, cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.ProductionOrderCompleted,
            ProductionEntityTypes.ProductionOrder,
            order.Id,
            userId,
            null,
            cancellationToken,
            moNumber: order.MoNumber,
            workCenterName: order.WorkCenter?.Name).ConfigureAwait(false);

        return Result<ProductionOrderDetailDto>.Success(Mapper.Map<ProductionOrderDetailDto>(order));
    }

    /// <inheritdoc />
    public async Task<Result<ProductionOrderDetailDto>> CloseAsync(int id, int userId, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await LoadOrderWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);
        if (order.Status != ProductionOrderStatus.Completed)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.InvalidMoStatusTransition, $"Cannot transition production order from {order.Status} to Closed.", 409);

        order.Status = ProductionOrderStatus.Closed;
        order.ClosedAtUtc = DateTime.UtcNow;
        order.ClosedByUserId = userId;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.ProductionOrderClosed,
            ProductionEntityTypes.ProductionOrder,
            order.Id,
            userId,
            null,
            cancellationToken,
            moNumber: order.MoNumber,
            workCenterName: order.WorkCenter?.Name).ConfigureAwait(false);

        return Result<ProductionOrderDetailDto>.Success(Mapper.Map<ProductionOrderDetailDto>(order));
    }

    /// <inheritdoc />
    public async Task<Result<ProductionOrderDetailDto>> CancelAsync(int id, int userId, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await LoadOrderWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);
        if (order.Status != ProductionOrderStatus.Draft && order.Status != ProductionOrderStatus.Released)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.InvalidMoStatusTransition, $"Cannot transition production order from {order.Status} to Cancelled.", 409);

        bool hasMovements = await Context.MaterialConsumptions.AnyAsync(c => c.ProductionOrderId == id, cancellationToken).ConfigureAwait(false)
            || await Context.ProductionOutputs.AnyAsync(o => o.ProductionOrderId == id, cancellationToken).ConfigureAwait(false);
        if (hasMovements)
            return Result<ProductionOrderDetailDto>.Failure(ProductionErrorCodes.InvalidMoStatusTransition, "Cannot cancel a production order with recorded material movements.", 409);

        order.Status = ProductionOrderStatus.Cancelled;
        order.CancelledAtUtc = DateTime.UtcNow;
        order.CancelledByUserId = userId;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.ProductionOrderCancelled,
            ProductionEntityTypes.ProductionOrder,
            order.Id,
            userId,
            null,
            cancellationToken,
            moNumber: order.MoNumber,
            workCenterName: order.WorkCenter?.Name).ConfigureAwait(false);

        return Result<ProductionOrderDetailDto>.Success(Mapper.Map<ProductionOrderDetailDto>(order));
    }

    /// <summary>
    /// Loads a production order with its lines and work-center navigation properties.
    /// </summary>
    private async Task<ProductionOrder?> LoadOrderWithDetailsAsync(int id, CancellationToken cancellationToken)
    {
        return await Context.ProductionOrders
            .Include(o => o.Lines)
            .Include(o => o.WorkCenter)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Builds a new production order entity from the create request.
    /// </summary>
    private static ProductionOrder BuildOrder(CreateProductionOrderRequest request, string moNumber, int userId)
    {
        return new ProductionOrder
        {
            MoNumber = moNumber,
            Status = ProductionOrderStatus.Draft,
            ParentProductId = request.ParentProductId,
            BomId = request.BomId,
            PlannedOutputQuantity = request.PlannedOutputQuantity,
            WorkCenterId = request.WorkCenterId,
            DestinationWarehouseId = request.DestinationWarehouseId,
            PlannedStartDate = request.PlannedStartDate,
            PlannedEndDate = request.PlannedEndDate,
            Notes = request.Notes,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };
    }

    /// <summary>
    /// Auto-populates input lines (from the BOM) and the single output line.
    /// </summary>
    private static void PopulateLinesFromBom(ProductionOrder order, CreateProductionOrderRequest request, BomDetailDto bom)
    {
        decimal multiplier = request.PlannedOutputQuantity;

        foreach (BomLineDto bomLine in bom.Lines)
        {
            ProductionOrderLine inputLine = new()
            {
                LineKind = ProductionOrderLineKind.Input,
                ProductId = bomLine.ChildProductId,
                PlannedQuantity = decimal.Round(bomLine.Quantity * multiplier, 4),
                ConsumedQuantity = 0m,
                ProducedQuantity = 0m
            };
            order.Lines.Add(inputLine);
        }

        ProductionOrderLine outputLine = new()
        {
            LineKind = ProductionOrderLineKind.Output,
            ProductId = request.ParentProductId,
            PlannedQuantity = request.PlannedOutputQuantity,
            ConsumedQuantity = 0m,
            ProducedQuantity = 0m
        };
        order.Lines.Add(outputLine);
    }

    /// <summary>
    /// Builds the production-order search query with optional filters applied.
    /// </summary>
    private IQueryable<ProductionOrder> BuildSearchQuery(SearchProductionOrdersRequest request)
    {
        IQueryable<ProductionOrder> query = Context.ProductionOrders.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(p => p.Status == request.Status);

        if (!string.IsNullOrWhiteSpace(request.MoNumber))
            query = query.Where(p => p.MoNumber.StartsWith(request.MoNumber));

        if (request.ParentProductId.HasValue)
            query = query.Where(p => p.ParentProductId == request.ParentProductId.Value);

        if (request.WorkCenterId.HasValue)
            query = query.Where(p => p.WorkCenterId == request.WorkCenterId.Value);

        if (request.DestinationWarehouseId.HasValue)
            query = query.Where(p => p.DestinationWarehouseId == request.DestinationWarehouseId.Value);

        if (request.DateFrom.HasValue)
            query = query.Where(p => p.CreatedAtUtc >= request.DateFrom.Value);

        if (request.DateTo.HasValue)
            query = query.Where(p => p.CreatedAtUtc <= request.DateTo.Value);

        return query;
    }

    /// <summary>
    /// Applies sorting to the production-order query.
    /// </summary>
    private static IQueryable<ProductionOrder> ApplySorting(IQueryable<ProductionOrder> query, string? sortBy, bool sortDescending)
    {
        return sortBy?.ToLowerInvariant() switch
        {
            "monumber" => sortDescending ? query.OrderByDescending(p => p.MoNumber) : query.OrderBy(p => p.MoNumber),
            "plannedstartdate" => sortDescending ? query.OrderByDescending(p => p.PlannedStartDate) : query.OrderBy(p => p.PlannedStartDate),
            "status" => sortDescending ? query.OrderByDescending(p => p.Status) : query.OrderBy(p => p.Status),
            _ => sortDescending ? query.OrderByDescending(p => p.CreatedAtUtc) : query.OrderBy(p => p.CreatedAtUtc)
        };
    }

    /// <summary>
    /// Publishes the event for a completed production order.
    /// </summary>
    private async Task PublishProductionOrderCompletedAsync(ProductionOrder order, decimal actualOutputQuantity, int completedByUserId, CancellationToken cancellationToken)
    {
        await _publishEndpoint.PublishWithCorrelationAsync(new ProductionOrderCompletedEvent
        {
            ProductionOrderId = order.Id,
            ProductionOrderNumber = order.MoNumber,
            ParentProductId = order.ParentProductId,
            PlannedOutputQuantity = order.PlannedOutputQuantity,
            ActualOutputQuantity = actualOutputQuantity,
            CompletedByUserId = completedByUserId,
            CompletedAtUtc = order.CompletedAtUtc ?? DateTime.UtcNow
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
    }
}
