namespace Warehouse.Infrastructure.Correlation;

/// <summary>
/// Scoped accessor that exposes a settable correlation ID, used by the MassTransit
/// <see cref="InboundCorrelationFilter{T}"/> to propagate the inbound message's
/// correlation ID into the consume scope so that downstream <see cref="ICorrelationIdAccessor"/>
/// reads (e.g. <c>PublishWithCorrelationAsync</c>) return the same value.
/// <para>Specification: CHG-ENH-008 §2.1 B2-B3, §3 V1; SDD-INFRA-001 §2.1-2.2.</para>
/// </summary>
public interface IMutableCorrelationIdAccessor
{
    /// <summary>
    /// Gets or sets the correlation ID for the current scope. Accepts any non-null,
    /// non-empty string and <c>null</c>; no trimming or normalization is performed.
    /// </summary>
    string? CorrelationId { get; set; }
}
