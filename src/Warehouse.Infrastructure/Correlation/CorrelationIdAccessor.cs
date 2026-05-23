using Microsoft.AspNetCore.Http;
using Warehouse.Infrastructure.Middleware;

namespace Warehouse.Infrastructure.Correlation;

/// <summary>
/// Composite accessor that returns the correlation ID for the current scope.
/// <para>
/// Lookup order:
/// </para>
/// <list type="number">
///   <item><description>
///     <see cref="IMutableCorrelationIdAccessor.CorrelationId"/> when non-null and
///     non-whitespace — populated inside MassTransit consume scopes by
///     <see cref="InboundCorrelationFilter{T}"/>.
///   </description></item>
///   <item><description>
///     <see cref="HttpContext.Items"/> entry written by
///     <see cref="CorrelationIdMiddleware"/> — populated inside HTTP request scopes.
///   </description></item>
/// </list>
/// <para>
/// Returns <c>null</c> when neither source carries a value (e.g. background tasks
/// outside any HTTP or consume scope).
/// </para>
/// <para>Specification: CHG-ENH-008 §2.3 B17-B18; SDD-INFRA-001 §2.1-2.2.</para>
/// </summary>
public sealed class CorrelationIdAccessor : ICorrelationIdAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IMutableCorrelationIdAccessor _mutable;

    /// <summary>
    /// Initializes a new instance with the HTTP context accessor and the scoped
    /// mutable accessor that consumer filters write to.
    /// </summary>
    public CorrelationIdAccessor(
        IHttpContextAccessor httpContextAccessor,
        IMutableCorrelationIdAccessor mutable)
    {
        _httpContextAccessor = httpContextAccessor;
        _mutable = mutable;
    }

    /// <inheritdoc />
    public string? CorrelationId
    {
        get
        {
            string? mutableValue = _mutable.CorrelationId;
            if (!string.IsNullOrWhiteSpace(mutableValue))
                return mutableValue;

            return ReadFromHttpContext();
        }
    }

    /// <summary>
    /// Reads the correlation ID written by <see cref="CorrelationIdMiddleware"/> into
    /// the current HTTP context's <see cref="HttpContext.Items"/> dictionary, or
    /// <c>null</c> when no HTTP context is available.
    /// </summary>
    private string? ReadFromHttpContext()
    {
        HttpContext? httpContext = _httpContextAccessor.HttpContext;

        if (httpContext is null)
            return null;

        if (httpContext.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out object? value)
            && value is string correlationId)
        {
            return correlationId;
        }

        return null;
    }
}
