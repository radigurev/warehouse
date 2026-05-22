using Warehouse.Production.DBModel.Models;

namespace Warehouse.Production.API.Interfaces;

/// <summary>
/// Wraps MassTransit publishing for production domain events with fire-and-forget try/catch
/// and ambient correlation-ID population. Provided as an injectable seam for unit testing.
/// </summary>
public interface IPublishEndpointWrapper
{
    /// <summary>
    /// Publishes a <c>MaterialConsumedEvent</c> for the specified consumption record.
    /// </summary>
    Task PublishMaterialConsumedAsync(MaterialConsumption consumption, string moNumber, CancellationToken cancellationToken);

    /// <summary>
    /// Publishes a <c>ProductionOutputEvent</c> for the specified output record.
    /// </summary>
    Task PublishProductionOutputAsync(ProductionOutput output, string moNumber, CancellationToken cancellationToken);

    /// <summary>
    /// Publishes a <c>ProductionOrderCompletedEvent</c> for the specified completed order.
    /// </summary>
    Task PublishProductionOrderCompletedAsync(ProductionOrder order, decimal actualOutputQuantity, int completedByUserId, CancellationToken cancellationToken);
}
