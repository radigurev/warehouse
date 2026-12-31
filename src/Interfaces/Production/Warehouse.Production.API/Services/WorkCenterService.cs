using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Services;
using Warehouse.Production.API.Constants;
using Warehouse.Production.API.Interfaces;
using Warehouse.Production.DBModel;
using Warehouse.Production.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Services;

/// <summary>
/// Implements work-center CRUD operations.
/// </summary>
public sealed class WorkCenterService : BaseEntityService<ProductionDbContext>, IWorkCenterService
{
    private readonly IInventoryClient _inventoryClient;
    private readonly IProductionEventService _eventService;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public WorkCenterService(
        ProductionDbContext context,
        IMapper mapper,
        IInventoryClient inventoryClient,
        IProductionEventService eventService)
        : base(context, mapper)
    {
        _inventoryClient = inventoryClient;
        _eventService = eventService;
    }

    /// <inheritdoc />
    public async Task<Result<WorkCenterDto>> CreateAsync(CreateWorkCenterRequest request, int userId, CancellationToken cancellationToken)
    {
        Result<WarehouseDetailDto> warehouseValidation = await _inventoryClient.GetWarehouseByIdAsync(request.WarehouseId, cancellationToken).ConfigureAwait(false);
        if (!warehouseValidation.IsSuccess)
            return Result<WorkCenterDto>.Failure(warehouseValidation.ErrorCode!, warehouseValidation.ErrorMessage!, warehouseValidation.StatusCode!.Value);

        bool duplicateCode = await Context.WorkCenters.AnyAsync(w => w.Code == request.Code, cancellationToken).ConfigureAwait(false);
        if (duplicateCode)
            return Result<WorkCenterDto>.Failure(ProductionErrorCodes.DuplicateWorkCenterCode, "A work center with this code already exists.", 409);

        WorkCenter workCenter = new()
        {
            Code = request.Code,
            Name = request.Name,
            WarehouseId = request.WarehouseId,
            Description = request.Description,
            CapacityPerHour = request.CapacityPerHour,
            Notes = request.Notes,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };

        Context.WorkCenters.Add(workCenter);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.WorkCenterCreated,
            ProductionEntityTypes.WorkCenter,
            workCenter.Id,
            userId,
            null,
            cancellationToken,
            workCenterName: workCenter.Name).ConfigureAwait(false);

        return MapToResult<WorkCenter, WorkCenterDto>(workCenter);
    }

    /// <inheritdoc />
    public async Task<Result<WorkCenterDto>> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        WorkCenter? workCenter = await Context.WorkCenters.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, cancellationToken).ConfigureAwait(false);
        if (workCenter is null)
            return Result<WorkCenterDto>.Failure(ProductionErrorCodes.WorkCenterNotFound, "Work center not found.", 404);

        return MapToResult<WorkCenter, WorkCenterDto>(workCenter);
    }

    /// <inheritdoc />
    public async Task<Result<PaginatedResponse<WorkCenterDto>>> SearchAsync(SearchWorkCentersRequest request, CancellationToken cancellationToken)
    {
        IQueryable<WorkCenter> query = BuildSearchQuery(request);
        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        query = ApplySorting(query, request.SortBy, request.SortDescending);

        List<WorkCenter> items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        IReadOnlyList<WorkCenterDto> dtos = Mapper.Map<IReadOnlyList<WorkCenterDto>>(items);
        PaginatedResponse<WorkCenterDto> response = new()
        {
            Items = dtos, Page = request.Page, PageSize = request.PageSize, TotalCount = totalCount
        };
        return Result<PaginatedResponse<WorkCenterDto>>.Success(response);
    }

    /// <inheritdoc />
    public async Task<Result<WorkCenterDto>> UpdateAsync(int id, UpdateWorkCenterRequest request, int userId, CancellationToken cancellationToken)
    {
        WorkCenter? workCenter = await Context.WorkCenters.FirstOrDefaultAsync(w => w.Id == id, cancellationToken).ConfigureAwait(false);
        if (workCenter is null)
            return Result<WorkCenterDto>.Failure(ProductionErrorCodes.WorkCenterNotFound, "Work center not found.", 404);

        Result<WarehouseDetailDto> warehouseValidation = await _inventoryClient.GetWarehouseByIdAsync(request.WarehouseId, cancellationToken).ConfigureAwait(false);
        if (!warehouseValidation.IsSuccess)
            return Result<WorkCenterDto>.Failure(warehouseValidation.ErrorCode!, warehouseValidation.ErrorMessage!, warehouseValidation.StatusCode!.Value);

        workCenter.Name = request.Name;
        workCenter.WarehouseId = request.WarehouseId;
        workCenter.Description = request.Description;
        workCenter.CapacityPerHour = request.CapacityPerHour;
        workCenter.Notes = request.Notes;
        workCenter.ModifiedAtUtc = DateTime.UtcNow;
        workCenter.ModifiedByUserId = userId;

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.WorkCenterUpdated,
            ProductionEntityTypes.WorkCenter,
            workCenter.Id,
            userId,
            null,
            cancellationToken,
            workCenterName: workCenter.Name).ConfigureAwait(false);

        return MapToResult<WorkCenter, WorkCenterDto>(workCenter);
    }

    /// <inheritdoc />
    public async Task<Result<WorkCenterDto>> DeactivateAsync(int id, int userId, CancellationToken cancellationToken)
    {
        WorkCenter? workCenter = await Context.WorkCenters.FirstOrDefaultAsync(w => w.Id == id, cancellationToken).ConfigureAwait(false);
        if (workCenter is null)
            return Result<WorkCenterDto>.Failure(ProductionErrorCodes.WorkCenterNotFound, "Work center not found.", 404);

        int activeOrders = await Context.ProductionOrders
            .CountAsync(p => p.WorkCenterId == id
                && (p.Status == ProductionOrderStatus.Released || p.Status == ProductionOrderStatus.InProgress),
                cancellationToken)
            .ConfigureAwait(false);

        if (activeOrders > 0)
            return Result<WorkCenterDto>.Failure(
                ProductionErrorCodes.WorkCenterInUse,
                $"Cannot deactivate work center - {activeOrders} active production order(s) reference it.",
                409);

        workCenter.IsActive = false;
        workCenter.ModifiedAtUtc = DateTime.UtcNow;
        workCenter.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.WorkCenterDeactivated,
            ProductionEntityTypes.WorkCenter,
            workCenter.Id,
            userId,
            null,
            cancellationToken,
            workCenterName: workCenter.Name).ConfigureAwait(false);

        return MapToResult<WorkCenter, WorkCenterDto>(workCenter);
    }

    /// <inheritdoc />
    public async Task<Result> DeleteAsync(int id, int userId, CancellationToken cancellationToken)
    {
        WorkCenter? workCenter = await Context.WorkCenters.FirstOrDefaultAsync(w => w.Id == id, cancellationToken).ConfigureAwait(false);
        if (workCenter is null)
            return Result.Failure(ProductionErrorCodes.WorkCenterNotFound, "Work center not found.", 404);

        int referencingOrders = await Context.ProductionOrders
            .CountAsync(p => p.WorkCenterId == id, cancellationToken)
            .ConfigureAwait(false);

        if (referencingOrders > 0)
            return Result.Failure(
                ProductionErrorCodes.WorkCenterInUse,
                $"Cannot delete work center - {referencingOrders} production order(s) reference it.",
                409);

        string deletedName = workCenter.Name;
        Context.WorkCenters.Remove(workCenter);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.WorkCenterDeleted,
            ProductionEntityTypes.WorkCenter,
            id,
            userId,
            null,
            cancellationToken,
            workCenterName: deletedName).ConfigureAwait(false);

        return Result.Success();
    }

    /// <summary>
    /// Builds the work-center search query with optional filters.
    /// </summary>
    private IQueryable<WorkCenter> BuildSearchQuery(SearchWorkCentersRequest request)
    {
        IQueryable<WorkCenter> query = Context.WorkCenters.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Name))
            query = query.Where(w => w.Name.Contains(request.Name));

        if (!string.IsNullOrWhiteSpace(request.Code))
            query = query.Where(w => w.Code.StartsWith(request.Code));

        if (request.WarehouseId.HasValue)
            query = query.Where(w => w.WarehouseId == request.WarehouseId.Value);

        if (request.IsActive.HasValue)
            query = query.Where(w => w.IsActive == request.IsActive.Value);

        return query;
    }

    /// <summary>
    /// Applies sorting to the work-center query.
    /// </summary>
    private static IQueryable<WorkCenter> ApplySorting(IQueryable<WorkCenter> query, string? sortBy, bool sortDescending)
    {
        return sortBy?.ToLowerInvariant() switch
        {
            "code" => sortDescending ? query.OrderByDescending(w => w.Code) : query.OrderBy(w => w.Code),
            "createdatutc" => sortDescending ? query.OrderByDescending(w => w.CreatedAtUtc) : query.OrderBy(w => w.CreatedAtUtc),
            _ => sortDescending ? query.OrderByDescending(w => w.Name) : query.OrderBy(w => w.Name)
        };
    }
}
