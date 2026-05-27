using AutoMapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.Models;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Production.API.Interfaces;
using Warehouse.Production.API.Services.Base;
using Warehouse.Production.DBModel;
using Warehouse.Production.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Production;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Production.API.Services;

/// <summary>
/// Implements production event history operations: record and search.
/// </summary>
public sealed class ProductionEventService : BaseProductionEntityService, IProductionEventService
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;
    private readonly ILogger<ProductionEventService> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public ProductionEventService(
        ProductionDbContext context,
        IMapper mapper,
        IPublishEndpoint publishEndpoint,
        ICorrelationIdAccessor correlationIdAccessor,
        ILogger<ProductionEventService> logger)
        : base(context, mapper)
    {
        _publishEndpoint = publishEndpoint;
        _correlationIdAccessor = correlationIdAccessor;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task RecordEventAsync(
        string eventType,
        string entityType,
        int entityId,
        int userId,
        string? payload,
        CancellationToken cancellationToken,
        string? moNumber = null,
        string? workCenterName = null)
    {
        ProductionEvent productionEvent = new()
        {
            EventType = eventType,
            EntityType = entityType,
            EntityId = entityId,
            UserId = userId,
            OccurredAtUtc = DateTime.UtcNow,
            Payload = payload,
            MoNumber = moNumber,
            WorkCenterName = workCenterName,
            CorrelationId = _correlationIdAccessor.CorrelationId
        };

        Context.ProductionEvents.Add(productionEvent);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new ProductionEventOccurredEvent
            {
                EventType = eventType,
                EntityType = entityType,
                EntityId = entityId,
                UserId = userId,
                OccurredAtUtc = productionEvent.OccurredAtUtc,
                Payload = payload,
                MoNumber = moNumber,
                WorkCenterName = workCenterName
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish ProductionEventOccurredEvent for {EventType} {EntityType}:{EntityId}",
                eventType, entityType, entityId);
        }
    }

    /// <inheritdoc />
    public async Task<Result<PaginatedResponse<ProductionEventDto>>> SearchAsync(
        SearchProductionEventsRequest request,
        CancellationToken cancellationToken)
    {
        IQueryable<ProductionEvent> query = BuildSearchQuery(request);

        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        List<ProductionEvent> items = await query
            .OrderByDescending(e => e.OccurredAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<ProductionEventDto> dtos = Mapper.Map<IReadOnlyList<ProductionEventDto>>(items);

        PaginatedResponse<ProductionEventDto> response = new()
        {
            Items = dtos,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        return Result<PaginatedResponse<ProductionEventDto>>.Success(response);
    }

    /// <summary>
    /// Builds the search query with optional filters applied.
    /// </summary>
    private IQueryable<ProductionEvent> BuildSearchQuery(SearchProductionEventsRequest request)
    {
        IQueryable<ProductionEvent> query = Context.ProductionEvents.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.EventType))
            query = query.Where(e => e.EventType == request.EventType);

        if (!string.IsNullOrWhiteSpace(request.EntityType))
            query = query.Where(e => e.EntityType == request.EntityType);

        if (request.EntityId.HasValue)
            query = query.Where(e => e.EntityId == request.EntityId.Value);

        if (request.UserId.HasValue)
            query = query.Where(e => e.UserId == request.UserId.Value);

        if (!string.IsNullOrWhiteSpace(request.MoNumber))
            query = query.Where(e => e.MoNumber == request.MoNumber);

        if (request.DateFrom.HasValue)
            query = query.Where(e => e.OccurredAtUtc >= request.DateFrom.Value);

        if (request.DateTo.HasValue)
            query = query.Where(e => e.OccurredAtUtc <= request.DateTo.Value);

        return query;
    }
}
