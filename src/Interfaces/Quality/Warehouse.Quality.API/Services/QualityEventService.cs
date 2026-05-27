using AutoMapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.Models;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.API.Services.Base;
using Warehouse.Quality.DBModel;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Services;

/// <summary>
/// Implements quality event recording (immutable audit log) and search.
/// </summary>
public sealed class QualityEventService : BaseQualityEntityService, IQualityEventService
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;
    private readonly ILogger<QualityEventService> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public QualityEventService(
        QualityDbContext context,
        IMapper mapper,
        IPublishEndpoint publishEndpoint,
        ICorrelationIdAccessor correlationIdAccessor,
        ILogger<QualityEventService> logger)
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
        string? inspectionOrderNumber = null,
        string? qualityTestCode = null)
    {
        QualityEvent qualityEvent = new()
        {
            EventType = eventType,
            EntityType = entityType,
            EntityId = entityId,
            UserId = userId,
            OccurredAtUtc = DateTime.UtcNow,
            Payload = payload,
            InspectionOrderNumber = inspectionOrderNumber,
            QualityTestCode = qualityTestCode,
            CorrelationId = _correlationIdAccessor.CorrelationId
        };

        Context.QualityEvents.Add(qualityEvent);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new QualityEventOccurredEvent
            {
                EventType = eventType,
                EntityType = entityType,
                EntityId = entityId,
                UserId = userId,
                OccurredAtUtc = qualityEvent.OccurredAtUtc,
                Payload = payload,
                InspectionOrderNumber = inspectionOrderNumber,
                QualityTestCode = qualityTestCode
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish QualityEventOccurredEvent for {EventType} {EntityType}:{EntityId}",
                eventType, entityType, entityId);
        }
    }

    /// <inheritdoc />
    public async Task<Result<PaginatedResponse<QualityEventDto>>> SearchAsync(
        SearchQualityEventsRequest request,
        CancellationToken cancellationToken)
    {
        IQueryable<QualityEvent> query = BuildSearchQuery(request);

        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        List<QualityEvent> items = await query
            .OrderByDescending(e => e.OccurredAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        IReadOnlyList<QualityEventDto> dtos = Mapper.Map<IReadOnlyList<QualityEventDto>>(items);

        PaginatedResponse<QualityEventDto> response = new()
        {
            Items = dtos,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        return Result<PaginatedResponse<QualityEventDto>>.Success(response);
    }

    /// <summary>
    /// Builds the search query applying optional filters.
    /// </summary>
    private IQueryable<QualityEvent> BuildSearchQuery(SearchQualityEventsRequest request)
    {
        IQueryable<QualityEvent> query = Context.QualityEvents.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.EventType))
            query = query.Where(e => e.EventType == request.EventType);

        if (!string.IsNullOrWhiteSpace(request.EntityType))
            query = query.Where(e => e.EntityType == request.EntityType);

        if (request.EntityId.HasValue)
            query = query.Where(e => e.EntityId == request.EntityId.Value);

        if (request.UserId.HasValue)
            query = query.Where(e => e.UserId == request.UserId.Value);

        if (!string.IsNullOrWhiteSpace(request.InspectionOrderNumber))
            query = query.Where(e => e.InspectionOrderNumber == request.InspectionOrderNumber);

        if (!string.IsNullOrWhiteSpace(request.QualityTestCode))
            query = query.Where(e => e.QualityTestCode == request.QualityTestCode);

        if (request.DateFrom.HasValue)
            query = query.Where(e => e.OccurredAtUtc >= request.DateFrom.Value);

        if (request.DateTo.HasValue)
            query = query.Where(e => e.OccurredAtUtc <= request.DateTo.Value);

        return query;
    }
}
