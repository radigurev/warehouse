using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Warehouse.Correlation;

/// <summary>
/// Extension methods for <see cref="IServiceCollection"/> to register correlation ID infrastructure.
/// </summary>
public static class CorrelationServiceCollectionExtensions
{
    /// <summary>
    /// Registers correlation ID infrastructure: IHttpContextAccessor and the delegating handler.
    /// </summary>
    public static IServiceCollection AddCorrelationId(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddTransient<CorrelationIdDelegatingHandler>();
        services.TryAddScoped<IMutableCorrelationIdAccessor, MutableCorrelationIdAccessor>();
        services.TryAddScoped<ICorrelationIdAccessor, CorrelationIdAccessor>();

        return services;
    }
}
