using AutoMapper;
using Warehouse.Infrastructure.Services;
using Warehouse.Production.DBModel;

namespace Warehouse.Production.API.Services.Base;

/// <summary>
/// Intermediate base class for production domain services.
/// Provides shared access to the production context and mapper.
/// </summary>
public abstract class BaseProductionEntityService : BaseEntityService<ProductionDbContext>
{
    /// <summary>
    /// Initializes a new instance with the specified production context and mapper.
    /// </summary>
    protected BaseProductionEntityService(ProductionDbContext context, IMapper mapper)
        : base(context, mapper)
    {
    }
}
