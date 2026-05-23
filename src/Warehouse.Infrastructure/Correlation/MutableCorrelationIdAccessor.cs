namespace Warehouse.Infrastructure.Correlation;

/// <summary>
/// Default scoped implementation of <see cref="IMutableCorrelationIdAccessor"/>.
/// A simple property bag; thread-safety is not required because each MassTransit
/// consume opens its own DI scope and the work inside is awaited sequentially.
/// <para>Specification: CHG-ENH-008 §7 (Implementation Notes).</para>
/// </summary>
public sealed class MutableCorrelationIdAccessor : IMutableCorrelationIdAccessor
{
    /// <inheritdoc />
    public string? CorrelationId { get; set; }
}
