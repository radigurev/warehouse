using MassTransit;
using Warehouse.Correlation;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Infrastructure.Correlation;

/// <summary>
/// Extension methods for publishing <see cref="ICorrelatedEvent"/> instances with automatic
/// correlation ID population from the current HTTP request context.
/// </summary>
public static class CorrelatedPublishExtensions
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Publishes the event with the current correlation ID; a failure is logged as a warning and never thrown.
    /// </summary>
    /// <typeparam name="T">The correlated event contract type.</typeparam>
    /// <param name="endpoint">The MassTransit publish endpoint.</param>
    /// <param name="event">The event instance to publish.</param>
    /// <param name="accessor">The correlation ID accessor for the current request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public static async Task PublishWithCorrelationAsync<T>(
        this IPublishEndpoint endpoint,
        T @event,
        ICorrelationIdAccessor accessor,
        CancellationToken cancellationToken)
        where T : class, ICorrelatedEvent
    {
        @event.CorrelationId = accessor.CorrelationId;

        try
        {
            await endpoint.Publish(@event, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to publish {EventType}: {@Event}", typeof(T).Name, @event);
        }
    }
}
