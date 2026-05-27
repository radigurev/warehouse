using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Warehouse.Correlation;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Infrastructure.Correlation;

/// <summary>
/// Open-generic MassTransit consume filter that propagates the inbound message's
/// <see cref="ICorrelatedEvent.CorrelationId"/> onto the scoped
/// <see cref="IMutableCorrelationIdAccessor"/>, so that any downstream code calling
/// <see cref="ICorrelationIdAccessor"/> (e.g. <c>PublishWithCorrelationAsync</c>)
/// from inside the consume scope returns the inbound correlation ID rather than <c>null</c>.
/// <para>
/// Wired centrally inside <c>AddWarehouseMessageBus</c>, so every consumer in every
/// microservice automatically inherits inbound correlation propagation.
/// </para>
/// <para>Specification: CHG-ENH-008 §2.1 B1-B5, §2.3 B11, B12, B19; SDD-INFRA-001 §2.1-2.2.</para>
/// </summary>
/// <typeparam name="T">The MassTransit message contract type.</typeparam>
public sealed class InboundCorrelationFilter<T> : IFilter<ConsumeContext<T>>
    where T : class
{
    /// <inheritdoc />
    public async Task Send(ConsumeContext<T> context, IPipe<ConsumeContext<T>> next)
    {
        TrySetCorrelationId(context);

        await next.Send(context).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void Probe(ProbeContext context)
    {
        context.CreateFilterScope("inbound-correlation");
    }

    /// <summary>
    /// Attempts to read the inbound message's correlation ID and copy it onto the
    /// scoped <see cref="IMutableCorrelationIdAccessor"/>. Per spec B12, the filter
    /// MUST NOT swallow exceptions thrown by the consumer pipeline, but a defensive
    /// try/catch here ensures that any unrelated misconfiguration of the filter itself
    /// (logging, provider lookup) never breaks an otherwise-valid consume.
    /// </summary>
    private static void TrySetCorrelationId(ConsumeContext<T> context)
    {
        if (context.Message is not ICorrelatedEvent correlated)
            return;

        string? incoming = correlated.CorrelationId;
        if (string.IsNullOrWhiteSpace(incoming))
            return;

        try
        {
            IServiceProvider? scopedProvider = ResolveScopedProvider(context);
            if (scopedProvider is null)
                return;

            IMutableCorrelationIdAccessor accessor =
                scopedProvider.GetRequiredService<IMutableCorrelationIdAccessor>();

            accessor.CorrelationId = incoming;
        }
        catch (Exception ex)
        {
            ILogger<InboundCorrelationFilter<T>>? logger =
                TryResolveLogger(context);
            logger?.LogWarning(
                ex,
                "InboundCorrelationFilter failed to propagate correlation ID for message type {MessageType}",
                typeof(T).FullName);
        }
    }

    /// <summary>
    /// Resolves the scoped <see cref="IServiceProvider"/> for the current consume,
    /// preferring the payload provider exposed by MassTransit's DI integration.
    /// </summary>
    private static IServiceProvider? ResolveScopedProvider(ConsumeContext<T> context)
    {
        if (context.TryGetPayload(out IServiceProvider? provider) && provider is not null)
            return provider;

        return null;
    }

    /// <summary>
    /// Best-effort attempt to resolve an <see cref="ILogger{T}"/> from the consume scope.
    /// Returns <c>null</c> when logging is not available; callers MUST tolerate a null logger.
    /// </summary>
    private static ILogger<InboundCorrelationFilter<T>>? TryResolveLogger(ConsumeContext<T> context)
    {
        try
        {
            if (context.TryGetPayload(out IServiceProvider? provider) && provider is not null)
                return provider.GetService<ILogger<InboundCorrelationFilter<T>>>();
        }
        catch
        {
        }

        return null;
    }
}
