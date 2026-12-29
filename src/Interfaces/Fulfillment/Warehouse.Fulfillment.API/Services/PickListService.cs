using AutoMapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using NLog;
using Warehouse.Common.Enums;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Fulfillment.API.Interfaces;
using Warehouse.Fulfillment.API.Services.Base;
using Warehouse.Fulfillment.DBModel;
using Warehouse.Fulfillment.DBModel.Models;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Fulfillment;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Fulfillment;
using Warehouse.ServiceModel.Responses;
using Warehouse.ServiceModel.Responses.Quality;

namespace Warehouse.Fulfillment.API.Services;

/// <summary>
/// Implements pick list operations: generate, confirm pick, cancel, search.
/// <para>See <see cref="IPickListService"/>.</para>
/// </summary>
public sealed class PickListService : BaseFulfillmentEntityService, IPickListService
{
    private static readonly NLog.Logger Logger = LogManager.GetCurrentClassLogger();
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;
    private readonly IFulfillmentEventService _eventService;
    private readonly IFulfillmentLookupResolver _lookupResolver;
    private readonly IInventoryClient _inventoryClient;
    private readonly IQualityClient _qualityClient;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public PickListService(
        FulfillmentDbContext context,
        IMapper mapper,
        IPublishEndpoint publishEndpoint,
        ICorrelationIdAccessor correlationIdAccessor,
        IFulfillmentEventService eventService,
        IFulfillmentLookupResolver lookupResolver,
        IInventoryClient inventoryClient,
        IQualityClient qualityClient)
        : base(context, mapper)
    {
        _publishEndpoint = publishEndpoint;
        _correlationIdAccessor = correlationIdAccessor;
        _eventService = eventService;
        _lookupResolver = lookupResolver;
        _inventoryClient = inventoryClient;
        _qualityClient = qualityClient;
    }

    /// <inheritdoc />
    public async Task<Result<PickListDetailDto>> GenerateAsync(GeneratePickListRequest request, int userId, CancellationToken cancellationToken)
    {
        SalesOrder? so = await Context.SalesOrders.Include(s => s.Lines).FirstOrDefaultAsync(s => s.Id == request.SalesOrderId, cancellationToken).ConfigureAwait(false);
        if (so is null) return Result<PickListDetailDto>.Failure("SO_NOT_FOUND", "Sales order not found.", 404);

        if (so.Status != nameof(SalesOrderStatus.Confirmed) && so.Status != nameof(SalesOrderStatus.Picking))
            return Result<PickListDetailDto>.Failure("SO_NOT_PICKABLE", "Sales order is not in a pickable status.", 409);

        Result<PickListDetailDto> stockCheck = await ValidateWarehouseWideStockAsync(so, cancellationToken).ConfigureAwait(false);
        if (!stockCheck.IsSuccess)
            return stockCheck;

        Result<PickListDetailDto> holdCheck = await EnsureNoQualityHoldAsync(so, cancellationToken).ConfigureAwait(false);
        if (!holdCheck.IsSuccess)
            return holdCheck;

        List<SalesOrderLine> unallocatedLines = GetUnallocatedLines(so);
        if (unallocatedLines.Count == 0) return Result<PickListDetailDto>.Failure("SO_FULLY_ALLOCATED", "All sales order lines are already allocated to pick lists.", 409);

        string pickListNumber = await GeneratePickListNumberAsync(cancellationToken).ConfigureAwait(false);

        PickList pickList = new() { PickListNumber = pickListNumber, SalesOrderId = so.Id, Status = nameof(PickListStatus.Pending), CreatedAtUtc = DateTime.UtcNow, CreatedByUserId = userId };

        foreach (SalesOrderLine soLine in unallocatedLines)
        {
            decimal remainingToAllocate = soLine.OrderedQuantity - GetAllocatedQuantity(soLine.Id);
            if (remainingToAllocate <= 0) continue;

            PickListLine plLine = new() { SalesOrderLineId = soLine.Id, ProductId = soLine.ProductId, WarehouseId = so.WarehouseId, RequestedQuantity = remainingToAllocate, Status = nameof(PickListStatus.Pending) };
            pickList.Lines.Add(plLine);
        }

        Context.PickLists.Add(pickList);

        if (so.Status == nameof(SalesOrderStatus.Confirmed))
            so.Status = nameof(SalesOrderStatus.Picking);

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _eventService.RecordEventAsync("PickListGenerated", "PickList", pickList.Id, userId, null, cancellationToken).ConfigureAwait(false);
        await PublishReservationRequestedAsync(pickList, so, userId, cancellationToken).ConfigureAwait(false);

        return await GetByIdAsync(pickList.Id, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Result<PickListDetailDto>> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        PickList? pickList = await GetPickListWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);
        if (pickList is null) return Result<PickListDetailDto>.Failure("PICK_LIST_NOT_FOUND", "Pick list not found.", 404);
        PickListDetailDto dto = Mapper.Map<PickListDetailDto>(pickList);
        dto = await EnrichDetailDtoAsync(dto, cancellationToken).ConfigureAwait(false);
        return Result<PickListDetailDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<PaginatedResponse<PickListDto>>> SearchAsync(SearchPickListsRequest request, CancellationToken cancellationToken)
    {
        IQueryable<PickList> query = BuildSearchQuery(request);
        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        IQueryable<PickList> sorted = request.SortDescending ? query.OrderByDescending(pl => pl.CreatedAtUtc) : query.OrderBy(pl => pl.CreatedAtUtc);
        List<PickList> items = await sorted
            .Include(pl => pl.SalesOrder)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<PickListDto> dtos = Mapper.Map<IReadOnlyList<PickListDto>>(items);
        dtos = await EnrichListDtosAsync(dtos, cancellationToken).ConfigureAwait(false);
        PaginatedResponse<PickListDto> response = new() { Items = dtos, Page = request.Page, PageSize = request.PageSize, TotalCount = totalCount };
        return Result<PaginatedResponse<PickListDto>>.Success(response);
    }

    /// <inheritdoc />
    public async Task<Result<PickListLineDto>> ConfirmPickAsync(int pickListId, int lineId, ConfirmPickRequest request, int userId, CancellationToken cancellationToken)
    {
        PickList? pickList = await Context.PickLists.Include(pl => pl.Lines).FirstOrDefaultAsync(pl => pl.Id == pickListId, cancellationToken).ConfigureAwait(false);
        if (pickList is null) return Result<PickListLineDto>.Failure("PICK_LIST_NOT_FOUND", "Pick list not found.", 404);

        PickListLine? line = pickList.Lines.FirstOrDefault(l => l.Id == lineId);
        if (line is null) return Result<PickListLineDto>.Failure("PICK_LIST_LINE_NOT_FOUND", "Pick list line not found.", 404);
        if (line.Status == nameof(PickListStatus.Completed)) return Result<PickListLineDto>.Failure("LINE_ALREADY_PICKED", "This pick list line has already been picked.", 409);
        if (request.ActualQuantity > line.RequestedQuantity) return Result<PickListLineDto>.Failure("OVER_PICK", "Picked quantity exceeds the requested quantity.", 409);

        line.ActualQuantity = request.ActualQuantity; line.Status = nameof(PickListStatus.Completed); line.PickedAtUtc = DateTime.UtcNow; line.PickedByUserId = userId;

        await UpdateSOPickedQuantityAsync(line, cancellationToken).ConfigureAwait(false);

        bool allPicked = pickList.Lines.All(l => l.Status == nameof(PickListStatus.Completed));
        if (allPicked) { pickList.Status = nameof(PickListStatus.Completed); pickList.CompletedAtUtc = DateTime.UtcNow; }

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (request.ActualQuantity < line.RequestedQuantity)
            await PublishReservationReleasedForShortPickAsync(pickList, line, userId, cancellationToken).ConfigureAwait(false);

        PickListLineDto dto = Mapper.Map<PickListLineDto>(line);
        dto = await EnrichLineDtoAsync(dto, cancellationToken).ConfigureAwait(false);
        return Result<PickListLineDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<PickListDetailDto>> CancelAsync(int id, int userId, CancellationToken cancellationToken)
    {
        PickList? pickList = await GetPickListWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);
        if (pickList is null) return Result<PickListDetailDto>.Failure("PICK_LIST_NOT_FOUND", "Pick list not found.", 404);
        if (pickList.Status == nameof(PickListStatus.Completed)) return Result<PickListDetailDto>.Failure("PICK_LIST_ALREADY_COMPLETED", "Pick list has already been completed.", 409);

        List<PickListLine> unpickedLines = pickList.Lines.Where(l => l.Status != nameof(PickListStatus.Completed)).ToList();
        pickList.Status = nameof(PickListStatus.Cancelled);

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await PublishReservationReleasedForCancelAsync(pickList, unpickedLines, userId, cancellationToken).ConfigureAwait(false);
        await _eventService.RecordEventAsync("PickListCancelled", "PickList", id, userId, null, cancellationToken).ConfigureAwait(false);

        PickListDetailDto dto = Mapper.Map<PickListDetailDto>(pickList);
        dto = await EnrichDetailDtoAsync(dto, cancellationToken).ConfigureAwait(false);
        return Result<PickListDetailDto>.Success(dto);
    }

    /// <summary>
    /// Enriches the pick list detail DTO with cross-schema display names (warehouse, per-line product + location).
    /// </summary>
    private async Task<PickListDetailDto> EnrichDetailDtoAsync(
        PickListDetailDto dto,
        CancellationToken cancellationToken)
    {
        string? warehouseName = await _lookupResolver.ResolveWarehouseNameAsync(dto.WarehouseId, cancellationToken).ConfigureAwait(false);

        IReadOnlyCollection<int> productIds = dto.Lines.Select(l => l.ProductId).Distinct().ToArray();
        IReadOnlyCollection<int> locationIds = dto.Lines.Where(l => l.SourceLocationId.HasValue).Select(l => l.SourceLocationId!.Value).Distinct().ToArray();

        IReadOnlyDictionary<int, (string Code, string Name)> products =
            await _lookupResolver.ResolveProductsAsync(productIds, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<int, string> locations =
            await _lookupResolver.ResolveStorageLocationCodesAsync(locationIds, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<PickListLineDto> enrichedLines = dto.Lines
            .Select(line => EnrichLine(line, products, locations))
            .ToArray();

        return dto with { WarehouseName = warehouseName, Lines = enrichedLines };
    }

    /// <summary>
    /// Returns a copy of the pick list line with product and source location display fields hydrated.
    /// </summary>
    private static PickListLineDto EnrichLine(
        PickListLineDto line,
        IReadOnlyDictionary<int, (string Code, string Name)> products,
        IReadOnlyDictionary<int, string> locations)
    {
        string? productCode = null;
        string? productName = null;
        if (products.TryGetValue(line.ProductId, out (string Code, string Name) info))
        {
            productCode = info.Code;
            productName = info.Name;
        }

        string? locationCode = line.SourceLocationId.HasValue
            ? locations.GetValueOrDefault(line.SourceLocationId.Value)
            : null;

        return line with { ProductCode = productCode, ProductName = productName, SourceLocationCode = locationCode };
    }

    /// <summary>
    /// Enriches a single pick list line DTO (used after ConfirmPickAsync).
    /// </summary>
    private async Task<PickListLineDto> EnrichLineDtoAsync(
        PickListLineDto dto,
        CancellationToken cancellationToken)
    {
        IReadOnlyCollection<int> productIds = new[] { dto.ProductId };
        IReadOnlyDictionary<int, (string Code, string Name)> products =
            await _lookupResolver.ResolveProductsAsync(productIds, cancellationToken).ConfigureAwait(false);

        IReadOnlyDictionary<int, string> locations = dto.SourceLocationId.HasValue
            ? await _lookupResolver.ResolveStorageLocationCodesAsync(new[] { dto.SourceLocationId.Value }, cancellationToken).ConfigureAwait(false)
            : new Dictionary<int, string>();

        return EnrichLine(dto, products, locations);
    }

    /// <summary>
    /// Batch-resolves warehouse names for the list view DTOs.
    /// </summary>
    private async Task<IReadOnlyList<PickListDto>> EnrichListDtosAsync(
        IReadOnlyList<PickListDto> dtos,
        CancellationToken cancellationToken)
    {
        if (dtos.Count == 0) return dtos;

        IReadOnlyCollection<int> warehouseIds = dtos.Select(d => d.WarehouseId).Distinct().ToArray();
        IReadOnlyDictionary<int, string> warehouseNames =
            await _lookupResolver.ResolveWarehouseNamesAsync(warehouseIds, cancellationToken).ConfigureAwait(false);

        return dtos
            .Select(d => d with { WarehouseName = warehouseNames.GetValueOrDefault(d.WarehouseId) })
            .ToArray();
    }

    /// <summary>
    /// Aggregates the SO's total demanded quantity per product across the remaining unallocated
    /// quantity and verifies that Inventory.API reports at least that much available stock
    /// warehouse-wide (sum across all locations) for each product. Short-circuits with
    /// <c>INSUFFICIENT_STOCK</c> (409) on the first under-supplied product per CHG-ENH-007 V5/B13.
    /// </summary>
    private async Task<Result<PickListDetailDto>> ValidateWarehouseWideStockAsync(
        SalesOrder so,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<int, decimal> demandByProduct = ComputeRemainingDemandPerProduct(so);

        foreach (KeyValuePair<int, decimal> entry in demandByProduct)
        {
            int productId = entry.Key;
            decimal requested = entry.Value;
            if (requested <= 0) continue;

            Result<StockAvailabilityResponse> stockResult = await _inventoryClient
                .GetAvailableStockAsync(so.WarehouseId, productId, cancellationToken)
                .ConfigureAwait(false);

            if (!stockResult.IsSuccess)
                return Result<PickListDetailDto>.Failure(
                    stockResult.ErrorCode!,
                    stockResult.ErrorMessage!,
                    stockResult.StatusCode!.Value,
                    new Dictionary<string, object?>
                    {
                        ["productId"] = productId,
                        ["warehouseId"] = so.WarehouseId
                    });

            decimal available = stockResult.Value!.TotalAvailableQuantity
                + await GetHeldQuantityAsync(so.Id, productId, cancellationToken).ConfigureAwait(false);
            if (available < requested)
                return Result<PickListDetailDto>.Failure(
                    CommonErrorCodes.InsufficientStock,
                    $"Insufficient stock for product {productId} at warehouse {so.WarehouseId}: requested {requested}, available {available}.",
                    409,
                    new Dictionary<string, object?>
                    {
                        ["productId"] = productId,
                        ["warehouseId"] = so.WarehouseId,
                        ["requested"] = requested,
                        ["available"] = available
                    });
        }

        return Result<PickListDetailDto>.Success(null!);
    }

    /// <summary>
    /// Verifies that no product on the sales order is currently on an active quality hold in the
    /// SO's warehouse. Iterates the distinct product IDs and short-circuits on the first product
    /// that returns <see cref="ActiveHoldsResponse.HasActiveHold"/> = true. A failure from
    /// <see cref="IQualityClient"/> (e.g., <c>SERVICE_UNAVAILABLE</c> when Polly is exhausted or
    /// the circuit is open) is propagated unchanged so the caller surfaces a 503 — fail-closed
    /// per CHG-FEAT-009 §2.3 B18. Runs AFTER the stock-availability gate and BEFORE
    /// <c>SaveChangesAsync</c>; no persistence occurs on failure.
    /// </summary>
    private async Task<Result<PickListDetailDto>> EnsureNoQualityHoldAsync(
        SalesOrder so,
        CancellationToken cancellationToken)
    {
        IReadOnlyCollection<int> distinctProductIds = so.Lines
            .Select(l => l.ProductId)
            .Distinct()
            .ToArray();

        foreach (int productId in distinctProductIds)
        {
            Result<ActiveHoldsResponse> holdResult = await _qualityClient
                .GetActiveHoldsAsync(so.WarehouseId, productId, cancellationToken)
                .ConfigureAwait(false);

            if (!holdResult.IsSuccess)
                return Result<PickListDetailDto>.Failure(
                    holdResult.ErrorCode!,
                    holdResult.ErrorMessage!,
                    holdResult.StatusCode!.Value);

            if (holdResult.Value!.HasActiveHold)
                return BuildHoldFailure(so.WarehouseId, productId, holdResult.Value);
        }

        return Result<PickListDetailDto>.Success(null!);
    }

    /// <summary>
    /// Builds the 409 <c>PRODUCT_ON_QUALITY_HOLD</c> failure with ProblemDetails extensions
    /// populated (<c>productId</c>, <c>warehouseId</c>, <c>activeHoldCount</c>, <c>holdIds</c>
    /// capped at 10). Per CHG-FEAT-009 §2.3 B19.
    /// </summary>
    private static Result<PickListDetailDto> BuildHoldFailure(
        int warehouseId,
        int productId,
        ActiveHoldsResponse holds)
    {
        int[] holdIds = holds.Holds.Take(10).Select(h => h.HoldId).ToArray();

        Dictionary<string, object?> extensions = new()
        {
            ["productId"] = productId,
            ["warehouseId"] = warehouseId,
            ["activeHoldCount"] = holds.ActiveHoldCount,
            ["holdIds"] = holdIds
        };

        return Result<PickListDetailDto>.Failure(
            FulfillmentErrorCodes.ProductOnQualityHold,
            $"Product {productId} has {holds.ActiveHoldCount} active quality hold(s) in warehouse {warehouseId} and cannot be picked.",
            409,
            extensions);
    }

    /// <summary>
    /// Builds a per-product map of remaining (unallocated) demand for the sales order. Existing
    /// pick-list allocations are subtracted so already-reserved quantities are not re-checked.
    /// </summary>
    private IReadOnlyDictionary<int, decimal> ComputeRemainingDemandPerProduct(SalesOrder so)
    {
        Dictionary<int, decimal> demand = [];
        foreach (SalesOrderLine line in so.Lines)
        {
            decimal remaining = line.OrderedQuantity - GetAllocatedQuantity(line.Id);
            if (remaining <= 0) continue;
            demand[line.ProductId] = demand.GetValueOrDefault(line.ProductId) + remaining;
        }
        return demand;
    }

    private async Task<PickList?> GetPickListWithDetailsAsync(int id, CancellationToken cancellationToken)
    {
        return await Context.PickLists
            .Include(pl => pl.Lines)
            .Include(pl => pl.SalesOrder)
            .FirstOrDefaultAsync(pl => pl.Id == id, cancellationToken).ConfigureAwait(false);
    }

    private List<SalesOrderLine> GetUnallocatedLines(SalesOrder so)
    {
        return so.Lines.Where(l => l.OrderedQuantity > GetAllocatedQuantity(l.Id)).ToList();
    }

    private decimal GetAllocatedQuantity(int soLineId)
    {
        return Context.PickListLines
            .Where(pll => pll.SalesOrderLineId == soLineId && pll.PickList.Status != nameof(PickListStatus.Cancelled))
            .Sum(pll => pll.ActualQuantity ?? pll.RequestedQuantity);
    }

    /// <summary>
    /// Sums what the sales order still has reserved for lines picked before their pick list was cancelled.
    /// </summary>
    private async Task<decimal> GetHeldQuantityAsync(int salesOrderId, int productId, CancellationToken cancellationToken)
    {
        return await Context.PickListLines
            .Where(pll => pll.PickList.SalesOrderId == salesOrderId && pll.ProductId == productId)
            .Where(pll => pll.PickList.Status == nameof(PickListStatus.Cancelled) && pll.Status == nameof(PickListStatus.Completed))
            .SumAsync(pll => pll.ActualQuantity ?? 0, cancellationToken).ConfigureAwait(false);
    }

    private async Task UpdateSOPickedQuantityAsync(PickListLine line, CancellationToken cancellationToken)
    {
        SalesOrderLine? soLine = await Context.SalesOrderLines.FirstOrDefaultAsync(l => l.Id == line.SalesOrderLineId, cancellationToken).ConfigureAwait(false);
        if (soLine is not null) soLine.PickedQuantity += line.ActualQuantity ?? 0;
    }

    private async Task PublishReservationRequestedAsync(PickList pickList, SalesOrder so, int userId, CancellationToken cancellationToken)
    {
        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new StockReservationRequestedEvent
            {
                PickListId = pickList.Id, PickListNumber = pickList.PickListNumber,
                SalesOrderId = so.Id, SalesOrderNumber = so.OrderNumber,
                RequestedByUserId = userId, RequestedAtUtc = DateTime.UtcNow,
                Lines = pickList.Lines.Select(l => new StockReservationLine { PickListLineId = l.Id, ProductId = l.ProductId, WarehouseId = l.WarehouseId, LocationId = l.LocationId, Quantity = l.RequestedQuantity }).ToList()
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) { Logger.Warn(ex, "Failed to publish {EventType} event", "StockReservationRequested"); }
    }

    private async Task PublishReservationReleasedForShortPickAsync(PickList pickList, PickListLine line, int userId, CancellationToken cancellationToken)
    {
        decimal releasedQty = line.RequestedQuantity - (line.ActualQuantity ?? 0);
        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new StockReservationReleasedEvent
            {
                PickListId = pickList.Id, PickListNumber = pickList.PickListNumber,
                SalesOrderId = pickList.SalesOrderId, ReleasedByUserId = userId, ReleasedAtUtc = DateTime.UtcNow,
                Lines = [new StockReservationLine { PickListLineId = line.Id, ProductId = line.ProductId, WarehouseId = line.WarehouseId, LocationId = line.LocationId, Quantity = releasedQty }]
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) { Logger.Warn(ex, "Failed to publish {EventType} event", "StockReservationReleased"); }
    }

    private async Task PublishReservationReleasedForCancelAsync(PickList pickList, List<PickListLine> unpickedLines, int userId, CancellationToken cancellationToken)
    {
        if (unpickedLines.Count == 0) return;
        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new StockReservationReleasedEvent
            {
                PickListId = pickList.Id, PickListNumber = pickList.PickListNumber,
                SalesOrderId = pickList.SalesOrderId, ReleasedByUserId = userId, ReleasedAtUtc = DateTime.UtcNow,
                Lines = unpickedLines.Select(l => new StockReservationLine { PickListLineId = l.Id, ProductId = l.ProductId, WarehouseId = l.WarehouseId, LocationId = l.LocationId, Quantity = l.RequestedQuantity }).ToList()
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) { Logger.Warn(ex, "Failed to publish {EventType} event", "StockReservationReleased"); }
    }

    private async Task<string> GeneratePickListNumberAsync(CancellationToken cancellationToken)
    {
        string datePrefix = $"PL-{DateTime.UtcNow:yyyyMMdd}-";
        int count = await Context.PickLists.CountAsync(pl => pl.PickListNumber.StartsWith(datePrefix), cancellationToken).ConfigureAwait(false);
        return $"{datePrefix}{(count + 1):D4}";
    }

    private IQueryable<PickList> BuildSearchQuery(SearchPickListsRequest request)
    {
        IQueryable<PickList> query = Context.PickLists.AsNoTracking();
        if (request.SalesOrderId.HasValue) query = query.Where(pl => pl.SalesOrderId == request.SalesOrderId.Value);
        if (!string.IsNullOrWhiteSpace(request.SalesOrderNumber)) query = query.Where(pl => pl.SalesOrder.OrderNumber.StartsWith(request.SalesOrderNumber));
        if (!string.IsNullOrWhiteSpace(request.Status)) query = query.Where(pl => pl.Status == request.Status);
        if (request.DateFrom.HasValue) query = query.Where(pl => pl.CreatedAtUtc >= request.DateFrom.Value);
        if (request.DateTo.HasValue) query = query.Where(pl => pl.CreatedAtUtc <= request.DateTo.Value);
        return query;
    }
}
