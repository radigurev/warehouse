using AutoMapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Infrastructure.Sequences;
using Warehouse.Infrastructure.Services;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.DBModel;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Services;

/// <summary>
/// Implements inspection order lifecycle operations, line management, and status transitions.
/// </summary>
public sealed class InspectionOrderService : BaseEntityService<QualityDbContext>, IInspectionOrderService
{
    private readonly IInventoryClient _inventoryClient;
    private readonly ISequenceGenerator _sequenceGenerator;
    private readonly IQualityEventService _eventService;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public InspectionOrderService(
        QualityDbContext context,
        IMapper mapper,
        IInventoryClient inventoryClient,
        ISequenceGenerator sequenceGenerator,
        IQualityEventService eventService,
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
    public async Task<Result<InspectionOrderDetailDto>> CreateAsync(CreateInspectionOrderRequest request, int userId, CancellationToken cancellationToken)
    {
        Result<WarehouseDetailDto> warehouseResult = await _inventoryClient.GetWarehouseByIdAsync(request.WarehouseId, cancellationToken).ConfigureAwait(false);
        if (!warehouseResult.IsSuccess)
            return Result<InspectionOrderDetailDto>.Failure(warehouseResult.ErrorCode!, warehouseResult.ErrorMessage!, warehouseResult.StatusCode!.Value);

        Result? sourceCheck = ValidateSourceReference(request);
        if (sourceCheck is not null)
            return Result<InspectionOrderDetailDto>.Failure(sourceCheck.ErrorCode!, sourceCheck.ErrorMessage!, sourceCheck.StatusCode!.Value);

        string inspectionNumber = await _sequenceGenerator.NextAsync("QI", cancellationToken).ConfigureAwait(false);
        InspectionOrder order = BuildOrder(request, inspectionNumber, sourceEventId: null, userId);

        Context.InspectionOrders.Add(order);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (request.Lines is not null)
        {
            foreach (AddInspectionLineRequest lineRequest in request.Lines)
            {
                Result<InspectionLineDto> lineResult = await AddLineAsync(order.Id, lineRequest, userId, cancellationToken).ConfigureAwait(false);
                if (!lineResult.IsSuccess)
                    return Result<InspectionOrderDetailDto>.Failure(lineResult.ErrorCode!, lineResult.ErrorMessage!, lineResult.StatusCode!.Value);
            }
        }

        await _eventService.RecordEventAsync(
            QualityEventTypes.InspectionOrderCreated, QualityEntityTypes.InspectionOrder,
            order.Id, userId, payload: null, cancellationToken,
            inspectionOrderNumber: order.InspectionOrderNumber).ConfigureAwait(false);

        await PublishInspectionCreatedAsync(order, userId, cancellationToken).ConfigureAwait(false);

        return await GetByIdAsync(order.Id, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Result<InspectionOrderDetailDto>> CreateFromConsumerAsync(
        CreateInspectionOrderRequest request,
        string sourceEventId,
        IReadOnlyList<AddInspectionLineRequest> initialLines,
        bool autoStart,
        int userId,
        CancellationToken cancellationToken)
    {
        Context.ChangeTracker.Clear();

        InspectionOrder? existing = await Context.InspectionOrders
            .FirstOrDefaultAsync(o => o.SourceEventId == sourceEventId, cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
            return await GetByIdAsync(existing.Id, cancellationToken).ConfigureAwait(false);

        string inspectionNumber = await _sequenceGenerator.NextAsync("QI", cancellationToken).ConfigureAwait(false);
        InspectionOrder order = BuildOrder(request, inspectionNumber, sourceEventId, userId);
        await AddConsumerLinesAsync(order, initialLines, userId, cancellationToken).ConfigureAwait(false);
        if (autoStart && order.Lines.Count > 0)
            MarkStarted(order, userId);

        await using IDbContextTransaction transaction = await Context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        Context.InspectionOrders.Add(order);
        try
        {
            await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            InspectionOrder? raced = await Context.InspectionOrders
                .FirstOrDefaultAsync(o => o.SourceEventId == sourceEventId, cancellationToken)
                .ConfigureAwait(false);
            if (raced is not null)
                return await GetByIdAsync(raced.Id, cancellationToken).ConfigureAwait(false);
            throw;
        }

        await RecordConsumerCreationAsync(order, userId, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        await PublishInspectionCreatedAsync(order, userId, cancellationToken).ConfigureAwait(false);

        return Result<InspectionOrderDetailDto>.Success(Mapper.Map<InspectionOrderDetailDto>(order));
    }

    /// <inheritdoc />
    public async Task<Result<InspectionOrderDetailDto>> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        InspectionOrder? order = await LoadOrderWithLinesAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InspectionOrderNotFound, "Inspection order not found.", 404);

        InspectionOrderDetailDto dto = Mapper.Map<InspectionOrderDetailDto>(order);
        return Result<InspectionOrderDetailDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<PaginatedResponse<InspectionOrderDto>>> SearchAsync(SearchInspectionOrdersRequest request, CancellationToken cancellationToken)
    {
        IQueryable<InspectionOrder> query = BuildSearchQuery(request);
        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        query = ApplySorting(query, request.SortBy, request.SortDescending);

        List<InspectionOrder> items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        IReadOnlyList<InspectionOrderDto> dtos = Mapper.Map<IReadOnlyList<InspectionOrderDto>>(items);
        PaginatedResponse<InspectionOrderDto> response = new()
        {
            Items = dtos, Page = request.Page, PageSize = request.PageSize, TotalCount = totalCount
        };
        return Result<PaginatedResponse<InspectionOrderDto>>.Success(response);
    }

    /// <inheritdoc />
    public async Task<Result<InspectionOrderDetailDto>> UpdateHeaderAsync(int id, UpdateInspectionOrderRequest request, int userId, CancellationToken cancellationToken)
    {
        InspectionOrder? order = await LoadOrderWithLinesAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InspectionOrderNotFound, "Inspection order not found.", 404);
        if (order.Status != InspectionOrderStatus.Draft)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InspectionOrderNotEditable, "Inspection order can only be edited in Draft status.", 409);

        if (request.WarehouseId != order.WarehouseId)
        {
            Result<WarehouseDetailDto> warehouseResult = await _inventoryClient.GetWarehouseByIdAsync(request.WarehouseId, cancellationToken).ConfigureAwait(false);
            if (!warehouseResult.IsSuccess)
                return Result<InspectionOrderDetailDto>.Failure(warehouseResult.ErrorCode!, warehouseResult.ErrorMessage!, warehouseResult.StatusCode!.Value);
        }

        order.WarehouseId = request.WarehouseId;
        order.Notes = request.Notes;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result<InspectionOrderDetailDto>.Success(Mapper.Map<InspectionOrderDetailDto>(order));
    }

    /// <inheritdoc />
    public async Task<Result<InspectionLineDto>> AddLineAsync(int orderId, AddInspectionLineRequest request, int userId, CancellationToken cancellationToken)
    {
        InspectionOrder? order = await Context.InspectionOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<InspectionLineDto>.Failure(QualityErrorCodes.InspectionOrderNotFound, "Inspection order not found.", 404);
        if (order.Status != InspectionOrderStatus.Draft)
            return Result<InspectionLineDto>.Failure(QualityErrorCodes.InspectionOrderNotEditable, "Inspection lines can only be added to a Draft order.", 409);

        QualityTest? test = await Context.QualityTests.FirstOrDefaultAsync(t => t.Id == request.QualityTestId, cancellationToken).ConfigureAwait(false);
        if (test is null)
            return Result<InspectionLineDto>.Failure(QualityErrorCodes.QtNotFound, "Quality test not found.", 404);
        if (test.Status == QualityTestStatus.Retired)
            return Result<InspectionLineDto>.Failure(QualityErrorCodes.QtRetired, "Cannot reference a retired quality test on a new inspection line.", 409);

        Result<ProductDetailDto> productResult = await _inventoryClient.GetProductByIdAsync(request.ProductId, cancellationToken).ConfigureAwait(false);
        if (!productResult.IsSuccess)
            return Result<InspectionLineDto>.Failure(productResult.ErrorCode!, productResult.ErrorMessage!, productResult.StatusCode!.Value);
        if (productResult.Value!.RequiresBatchTracking && !request.BatchId.HasValue)
            return Result<InspectionLineDto>.Failure(QualityErrorCodes.BatchRequired, "A batch ID is required for products with batch tracking enabled.", 400);

        if (request.BatchId.HasValue)
        {
            Result<BatchDto> batchResult = await _inventoryClient.GetBatchByIdAsync(request.BatchId.Value, cancellationToken).ConfigureAwait(false);
            if (!batchResult.IsSuccess)
                return Result<InspectionLineDto>.Failure(QualityErrorCodes.InvalidBatch, $"Batch {request.BatchId.Value} does not exist.", 400);
            if (batchResult.Value!.ProductId != request.ProductId)
                return Result<InspectionLineDto>.Failure(QualityErrorCodes.InvalidBatch, $"Batch {request.BatchId.Value} does not belong to product {request.ProductId}.", 400);
        }

        if (request.LocationId.HasValue)
        {
            Result<StorageLocationDto> locationResult = await _inventoryClient.GetLocationByIdAsync(request.LocationId.Value, cancellationToken).ConfigureAwait(false);
            if (!locationResult.IsSuccess)
                return Result<InspectionLineDto>.Failure(QualityErrorCodes.InvalidLocation, $"Storage location {request.LocationId.Value} does not exist.", 400);
            if (locationResult.Value!.WarehouseId != order.WarehouseId)
                return Result<InspectionLineDto>.Failure(QualityErrorCodes.InvalidLocation, $"Storage location {request.LocationId.Value} does not belong to the order's warehouse {order.WarehouseId}.", 400);
        }

        Result? duplicateCheck = CheckLineUniqueness(order, request);
        if (duplicateCheck is not null)
            return Result<InspectionLineDto>.Failure(duplicateCheck.ErrorCode!, duplicateCheck.ErrorMessage!, duplicateCheck.StatusCode!.Value);

        InspectionLine line = BuildInspectionLine(orderId, test, request, userId);
        Context.InspectionLines.Add(line);
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.InspectionLineAdded, QualityEntityTypes.InspectionLine,
            line.Id, userId, payload: null, cancellationToken,
            inspectionOrderNumber: order.InspectionOrderNumber, qualityTestCode: test.Code).ConfigureAwait(false);

        return MapToResult<InspectionLine, InspectionLineDto>(line);
    }

    /// <inheritdoc />
    public async Task<Result<InspectionLineDto>> UpdateLineAsync(int orderId, int lineId, UpdateInspectionLineRequest request, int userId, CancellationToken cancellationToken)
    {
        InspectionOrder? order = await Context.InspectionOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<InspectionLineDto>.Failure(QualityErrorCodes.InspectionOrderNotFound, "Inspection order not found.", 404);
        if (order.Status != InspectionOrderStatus.Draft)
            return Result<InspectionLineDto>.Failure(QualityErrorCodes.InspectionOrderNotEditable, "Inspection lines can only be updated on a Draft order.", 409);

        InspectionLine? line = order.Lines.FirstOrDefault(l => l.Id == lineId);
        if (line is null)
            return Result<InspectionLineDto>.Failure(QualityErrorCodes.InspectionLineNotFound, "Inspection line not found on this order.", 404);

        line.SampledQuantity = request.SampledQuantity;
        line.Notes = request.Notes;
        line.ModifiedAtUtc = DateTime.UtcNow;
        line.ModifiedByUserId = userId;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.InspectionLineUpdated, QualityEntityTypes.InspectionLine,
            line.Id, userId, payload: null, cancellationToken,
            inspectionOrderNumber: order.InspectionOrderNumber).ConfigureAwait(false);

        return MapToResult<InspectionLine, InspectionLineDto>(line);
    }

    /// <inheritdoc />
    public async Task<Result> RemoveLineAsync(int orderId, int lineId, int userId, CancellationToken cancellationToken)
    {
        InspectionOrder? order = await Context.InspectionOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result.Failure(QualityErrorCodes.InspectionOrderNotFound, "Inspection order not found.", 404);
        if (order.Status != InspectionOrderStatus.Draft)
            return Result.Failure(QualityErrorCodes.InspectionOrderNotEditable, "Inspection lines can only be removed from a Draft order.", 409);

        InspectionLine? line = order.Lines.FirstOrDefault(l => l.Id == lineId);
        if (line is null)
            return Result.Failure(QualityErrorCodes.InspectionLineNotFound, "Inspection line not found on this order.", 404);

        Context.InspectionLines.Remove(line);
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.InspectionLineRemoved, QualityEntityTypes.InspectionLine,
            lineId, userId, payload: null, cancellationToken,
            inspectionOrderNumber: order.InspectionOrderNumber).ConfigureAwait(false);

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<InspectionOrderDetailDto>> StartAsync(int id, int userId, CancellationToken cancellationToken)
    {
        InspectionOrder? order = await LoadOrderWithLinesAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InspectionOrderNotFound, "Inspection order not found.", 404);
        if (order.Status != InspectionOrderStatus.Draft)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InvalidInspectionStatusTransition, $"Cannot transition inspection order from {order.Status} to InProgress.", 409);
        if (order.Lines.Count == 0)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InspectionOrderRequiresLines, "Inspection order must have at least one line before it can be started.", 409);

        MarkStarted(order, userId);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.InspectionOrderStarted, QualityEntityTypes.InspectionOrder,
            order.Id, userId, payload: null, cancellationToken,
            inspectionOrderNumber: order.InspectionOrderNumber).ConfigureAwait(false);

        return Result<InspectionOrderDetailDto>.Success(Mapper.Map<InspectionOrderDetailDto>(order));
    }

    /// <inheritdoc />
    public async Task<Result<InspectionOrderDetailDto>> CompleteAsync(int id, int userId, CancellationToken cancellationToken)
    {
        InspectionOrder? order = await LoadOrderWithLinesAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InspectionOrderNotFound, "Inspection order not found.", 404);
        if (order.Status != InspectionOrderStatus.InProgress)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InvalidInspectionStatusTransition, $"Cannot transition inspection order from {order.Status} to Completed.", 409);

        IReadOnlyList<TestExecution> latestExecutions = await LoadLatestExecutionsPerLineAsync(order, cancellationToken).ConfigureAwait(false);
        Result? missingCheck = CheckAllLinesHaveExecution(order, latestExecutions);
        if (missingCheck is not null)
            return Result<InspectionOrderDetailDto>.Failure(missingCheck.ErrorCode!, missingCheck.ErrorMessage!, missingCheck.StatusCode!.Value);

        (string aggregate, int failedCount) = ComputeAggregateResult(latestExecutions);
        order.Status = InspectionOrderStatus.Completed;
        order.AggregateResult = aggregate;
        order.CompletedAtUtc = DateTime.UtcNow;
        order.CompletedByUserId = userId;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        ApplyLineResults(order, latestExecutions);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await PublishInspectionCompletedAsync(order, order.Lines.Count, failedCount, userId, cancellationToken).ConfigureAwait(false);
        if (aggregate != TestExecutionOutcome.Passed)
        {
            IReadOnlyList<QualityInspectionFailedLine> snapshots = BuildFailedLineSnapshots(order, latestExecutions);
            await PublishInspectionFailedAsync(order, snapshots, cancellationToken).ConfigureAwait(false);
        }

        await _eventService.RecordEventAsync(
            QualityEventTypes.InspectionOrderCompleted, QualityEntityTypes.InspectionOrder,
            order.Id, userId, payload: null, cancellationToken,
            inspectionOrderNumber: order.InspectionOrderNumber).ConfigureAwait(false);

        return Result<InspectionOrderDetailDto>.Success(Mapper.Map<InspectionOrderDetailDto>(order));
    }

    /// <inheritdoc />
    public async Task<Result<InspectionOrderDetailDto>> CloseAsync(int id, int userId, CancellationToken cancellationToken)
    {
        InspectionOrder? order = await LoadOrderWithLinesAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InspectionOrderNotFound, "Inspection order not found.", 404);
        if (order.Status != InspectionOrderStatus.Completed)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InvalidInspectionStatusTransition, $"Cannot transition inspection order from {order.Status} to Closed.", 409);

        order.Status = InspectionOrderStatus.Closed;
        order.ClosedAtUtc = DateTime.UtcNow;
        order.ClosedByUserId = userId;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.InspectionOrderClosed, QualityEntityTypes.InspectionOrder,
            order.Id, userId, payload: null, cancellationToken,
            inspectionOrderNumber: order.InspectionOrderNumber).ConfigureAwait(false);

        return Result<InspectionOrderDetailDto>.Success(Mapper.Map<InspectionOrderDetailDto>(order));
    }

    /// <inheritdoc />
    public async Task<Result<InspectionOrderDetailDto>> CancelAsync(int id, int userId, CancellationToken cancellationToken)
    {
        InspectionOrder? order = await LoadOrderWithLinesAsync(id, cancellationToken).ConfigureAwait(false);
        if (order is null)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InspectionOrderNotFound, "Inspection order not found.", 404);
        if (order.Status != InspectionOrderStatus.Draft && order.Status != InspectionOrderStatus.InProgress)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InvalidInspectionStatusTransition, $"Cannot transition inspection order from {order.Status} to Cancelled.", 409);

        bool hasExecutions = await Context.TestExecutions.AnyAsync(e => e.InspectionOrderId == id, cancellationToken).ConfigureAwait(false);
        if (hasExecutions)
            return Result<InspectionOrderDetailDto>.Failure(QualityErrorCodes.InvalidInspectionStatusTransition, "Cannot cancel an inspection order that has recorded test executions.", 409);

        order.Status = InspectionOrderStatus.Cancelled;
        order.CancelledAtUtc = DateTime.UtcNow;
        order.CancelledByUserId = userId;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.InspectionOrderCancelled, QualityEntityTypes.InspectionOrder,
            order.Id, userId, payload: null, cancellationToken,
            inspectionOrderNumber: order.InspectionOrderNumber).ConfigureAwait(false);

        return Result<InspectionOrderDetailDto>.Success(Mapper.Map<InspectionOrderDetailDto>(order));
    }

    /// <summary>
    /// Loads an inspection order with its line collection.
    /// </summary>
    private async Task<InspectionOrder?> LoadOrderWithLinesAsync(int id, CancellationToken cancellationToken)
    {
        return await Context.InspectionOrders
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Validates the (TriggerSource, SourceReferenceType, SourceReferenceId) tuple shape.
    /// </summary>
    private static Result? ValidateSourceReference(CreateInspectionOrderRequest request)
    {
        if (request.TriggerSource == InspectionTriggerSource.Manual)
            return null;

        if (string.IsNullOrWhiteSpace(request.SourceReferenceType) || !request.SourceReferenceId.HasValue || request.SourceReferenceId.Value <= 0)
            return Result.Failure(QualityErrorCodes.InvalidSourceReference, "Source reference type and ID are required when trigger source is not Manual.", 400);

        return null;
    }

    /// <summary>
    /// Builds a new inspection order entity from the supplied request.
    /// </summary>
    private static InspectionOrder BuildOrder(CreateInspectionOrderRequest request, string inspectionNumber, string? sourceEventId, int userId)
    {
        return new InspectionOrder
        {
            InspectionOrderNumber = inspectionNumber,
            TriggerSource = request.TriggerSource,
            SourceReferenceType = request.SourceReferenceType,
            SourceReferenceId = request.SourceReferenceId,
            SourceReferenceNumber = request.SourceReferenceNumber,
            SourceEventId = sourceEventId,
            WarehouseId = request.WarehouseId,
            Status = InspectionOrderStatus.Draft,
            AggregateResult = TestExecutionOutcome.Pending,
            Notes = request.Notes,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };
    }

    /// <summary>
    /// Checks that the (QualityTestId, ProductId, BatchId) tuple is unique within the order.
    /// </summary>
    private static Result? CheckLineUniqueness(InspectionOrder order, AddInspectionLineRequest request)
    {
        bool duplicate = order.Lines.Any(l =>
            l.QualityTestId == request.QualityTestId
            && l.ProductId == request.ProductId
            && l.BatchId == request.BatchId);
        return duplicate
            ? Result.Failure(QualityErrorCodes.DuplicateInspectionLine, "An inspection line with this quality test, product, and batch already exists on this order.", 409)
            : null;
    }

    /// <summary>
    /// Builds an inspection line entity snapshotting the quality test.
    /// </summary>
    private static InspectionLine BuildInspectionLine(int orderId, QualityTest test, AddInspectionLineRequest request, int userId)
    {
        return new InspectionLine
        {
            InspectionOrderId = orderId,
            QualityTestId = test.Id,
            QualityTestCode = test.Code,
            QualityTestVersion = test.Version,
            MeasurementKind = test.MeasurementKind,
            ProductId = request.ProductId,
            BatchId = request.BatchId,
            LocationId = request.LocationId,
            SampledQuantity = request.SampledQuantity,
            ExecutionStatus = InspectionLineExecutionStatus.Pending,
            LineResult = TestExecutionOutcome.Pending,
            Notes = request.Notes,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };
    }

    /// <summary>
    /// Adds one line per requested quality test to a consumer-created order.
    /// </summary>
    private async Task AddConsumerLinesAsync(InspectionOrder order, IReadOnlyList<AddInspectionLineRequest> lines, int userId, CancellationToken cancellationToken)
    {
        List<int> testIds = lines.Select(l => l.QualityTestId).Distinct().ToList();
        Dictionary<int, QualityTest> tests = await Context.QualityTests
            .Where(t => testIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, cancellationToken).ConfigureAwait(false);

        foreach (AddInspectionLineRequest line in lines)
            order.Lines.Add(BuildInspectionLine(order.Id, tests[line.QualityTestId], line, userId));
    }

    /// <summary>
    /// Records the audit events of a consumer-created order.
    /// </summary>
    private async Task RecordConsumerCreationAsync(InspectionOrder order, int userId, CancellationToken cancellationToken)
    {
        foreach (InspectionLine line in order.Lines)
        {
            await _eventService.RecordEventAsync(
                QualityEventTypes.InspectionLineAdded, QualityEntityTypes.InspectionLine,
                line.Id, userId, payload: null, cancellationToken,
                inspectionOrderNumber: order.InspectionOrderNumber, qualityTestCode: line.QualityTestCode).ConfigureAwait(false);
        }

        await _eventService.RecordEventAsync(
            QualityEventTypes.InspectionOrderCreated, QualityEntityTypes.InspectionOrder,
            order.Id, userId, payload: null, cancellationToken,
            inspectionOrderNumber: order.InspectionOrderNumber).ConfigureAwait(false);

        if (order.Status != InspectionOrderStatus.InProgress)
            return;

        await _eventService.RecordEventAsync(
            QualityEventTypes.InspectionOrderStarted, QualityEntityTypes.InspectionOrder,
            order.Id, userId, payload: null, cancellationToken,
            inspectionOrderNumber: order.InspectionOrderNumber).ConfigureAwait(false);
    }

    /// <summary>
    /// Sets the status and audit fields of a started order.
    /// </summary>
    private static void MarkStarted(InspectionOrder order, int userId)
    {
        order.Status = InspectionOrderStatus.InProgress;
        order.StartedAtUtc = DateTime.UtcNow;
        order.StartedByUserId = userId;
        order.ModifiedAtUtc = DateTime.UtcNow;
        order.ModifiedByUserId = userId;
    }

    /// <summary>
    /// Loads the latest TestExecution row per line on the order.
    /// </summary>
    private async Task<IReadOnlyList<TestExecution>> LoadLatestExecutionsPerLineAsync(InspectionOrder order, CancellationToken cancellationToken)
    {
        List<TestExecution> executions = await Context.TestExecutions
            .AsNoTracking()
            .Where(e => e.InspectionOrderId == order.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        return executions
            .GroupBy(e => e.InspectionLineId)
            .Select(g => g.OrderByDescending(e => e.ExecutedAtUtc).First())
            .ToList();
    }

    /// <summary>
    /// Verifies every line on the order has at least one execution.
    /// </summary>
    private static Result? CheckAllLinesHaveExecution(InspectionOrder order, IReadOnlyList<TestExecution> latestExecutions)
    {
        HashSet<int> linesWithExecution = latestExecutions.Select(e => e.InspectionLineId).ToHashSet();
        bool missing = order.Lines.Any(l => !linesWithExecution.Contains(l.Id));
        return missing
            ? Result.Failure(QualityErrorCodes.InspectionLineMissingExecution, "Every inspection line must have at least one test execution before completion.", 409)
            : null;
    }

    /// <summary>
    /// Computes the aggregate result of the order: Failed if any line failed, else Inconclusive
    /// if any line inconclusive, else Passed.
    /// </summary>
    private static (string aggregate, int failedCount) ComputeAggregateResult(IReadOnlyList<TestExecution> latestExecutions)
    {
        int failed = latestExecutions.Count(e => e.Outcome == TestExecutionOutcome.Failed);
        bool anyInconclusive = latestExecutions.Any(e => e.Outcome == TestExecutionOutcome.Inconclusive);

        string aggregate = failed > 0
            ? TestExecutionOutcome.Failed
            : anyInconclusive
                ? TestExecutionOutcome.Inconclusive
                : TestExecutionOutcome.Passed;
        return (aggregate, failed);
    }

    /// <summary>
    /// Propagates the latest execution outcome onto each inspection line.
    /// </summary>
    private static void ApplyLineResults(InspectionOrder order, IReadOnlyList<TestExecution> latestExecutions)
    {
        Dictionary<int, TestExecution> byLine = latestExecutions.ToDictionary(e => e.InspectionLineId);
        foreach (InspectionLine line in order.Lines)
        {
            if (byLine.TryGetValue(line.Id, out TestExecution? latest))
            {
                line.LineResult = latest.Outcome;
                line.ExecutionStatus = InspectionLineExecutionStatus.Completed;
            }
        }
    }

    /// <summary>
    /// Builds the failed-line snapshot payload for the QualityInspectionFailedEvent.
    /// </summary>
    private static IReadOnlyList<QualityInspectionFailedLine> BuildFailedLineSnapshots(InspectionOrder order, IReadOnlyList<TestExecution> latestExecutions)
    {
        Dictionary<int, TestExecution> byLine = latestExecutions.ToDictionary(e => e.InspectionLineId);
        List<QualityInspectionFailedLine> snapshots = new();

        foreach (InspectionLine line in order.Lines)
        {
            if (!byLine.TryGetValue(line.Id, out TestExecution? latest))
                continue;
            if (latest.Outcome == TestExecutionOutcome.Passed)
                continue;

            snapshots.Add(new QualityInspectionFailedLine
            {
                QualityTestCode = line.QualityTestCode,
                ProductId = line.ProductId,
                BatchId = line.BatchId,
                Outcome = latest.Outcome,
                NumericValue = latest.NumericValue,
                BooleanValue = latest.BooleanValue,
                VisualPassed = latest.VisualPassed,
                Notes = latest.Notes
            });
        }

        return snapshots;
    }

    /// <summary>
    /// Builds the inspection-order search query with optional filters applied.
    /// </summary>
    private IQueryable<InspectionOrder> BuildSearchQuery(SearchInspectionOrdersRequest request)
    {
        IQueryable<InspectionOrder> query = Context.InspectionOrders.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(o => o.Status == request.Status);

        if (!string.IsNullOrWhiteSpace(request.TriggerSource))
            query = query.Where(o => o.TriggerSource == request.TriggerSource);

        if (!string.IsNullOrWhiteSpace(request.SourceReferenceType))
            query = query.Where(o => o.SourceReferenceType == request.SourceReferenceType);

        if (request.SourceReferenceId.HasValue)
            query = query.Where(o => o.SourceReferenceId == request.SourceReferenceId.Value);

        if (request.WarehouseId.HasValue)
            query = query.Where(o => o.WarehouseId == request.WarehouseId.Value);

        if (request.ProductId.HasValue)
            query = query.Where(o => o.Lines.Any(l => l.ProductId == request.ProductId.Value));

        if (request.BatchId.HasValue)
            query = query.Where(o => o.Lines.Any(l => l.BatchId == request.BatchId.Value));

        if (!string.IsNullOrWhiteSpace(request.AggregateResult))
            query = query.Where(o => o.AggregateResult == request.AggregateResult);

        if (!string.IsNullOrWhiteSpace(request.InspectionOrderNumber))
            query = query.Where(o => o.InspectionOrderNumber.StartsWith(request.InspectionOrderNumber));

        if (request.DateFrom.HasValue)
            query = query.Where(o => o.CreatedAtUtc >= request.DateFrom.Value);

        if (request.DateTo.HasValue)
            query = query.Where(o => o.CreatedAtUtc <= request.DateTo.Value);

        return query;
    }

    /// <summary>
    /// Applies sorting to the inspection-order query.
    /// </summary>
    private static IQueryable<InspectionOrder> ApplySorting(IQueryable<InspectionOrder> query, string? sortBy, bool sortDescending)
    {
        return sortBy?.ToLowerInvariant() switch
        {
            "inspectionordernumber" => sortDescending ? query.OrderByDescending(o => o.InspectionOrderNumber) : query.OrderBy(o => o.InspectionOrderNumber),
            "status" => sortDescending ? query.OrderByDescending(o => o.Status) : query.OrderBy(o => o.Status),
            _ => sortDescending ? query.OrderByDescending(o => o.CreatedAtUtc) : query.OrderBy(o => o.CreatedAtUtc)
        };
    }

    /// <summary>
    /// Publishes the event for a created inspection order.
    /// </summary>
    private async Task PublishInspectionCreatedAsync(InspectionOrder order, int userId, CancellationToken cancellationToken)
    {
        await _publishEndpoint.PublishWithCorrelationAsync(new QualityInspectionCreatedEvent
        {
            InspectionOrderId = order.Id,
            InspectionOrderNumber = order.InspectionOrderNumber,
            TriggerSource = order.TriggerSource,
            SourceReferenceType = order.SourceReferenceType,
            SourceReferenceId = order.SourceReferenceId,
            WarehouseId = order.WarehouseId,
            CreatedByUserId = userId,
            CreatedAtUtc = order.CreatedAtUtc
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Publishes the event for a completed inspection order.
    /// </summary>
    private async Task PublishInspectionCompletedAsync(InspectionOrder order, int lineCount, int failedLineCount, int userId, CancellationToken cancellationToken)
    {
        await _publishEndpoint.PublishWithCorrelationAsync(new QualityInspectionCompletedEvent
        {
            InspectionOrderId = order.Id,
            InspectionOrderNumber = order.InspectionOrderNumber,
            Result = order.AggregateResult,
            LineCount = lineCount,
            FailedLineCount = failedLineCount,
            CompletedByUserId = userId,
            CompletedAtUtc = order.CompletedAtUtc ?? DateTime.UtcNow
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Publishes the event for an inspection order with a failed or inconclusive result.
    /// </summary>
    private async Task PublishInspectionFailedAsync(InspectionOrder order, IReadOnlyList<QualityInspectionFailedLine> failedSnapshots, CancellationToken cancellationToken)
    {
        await _publishEndpoint.PublishWithCorrelationAsync(new QualityInspectionFailedEvent
        {
            InspectionOrderId = order.Id,
            InspectionOrderNumber = order.InspectionOrderNumber,
            Result = order.AggregateResult,
            FailedLineSnapshots = failedSnapshots,
            CompletedAtUtc = order.CompletedAtUtc ?? DateTime.UtcNow
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
    }
}
