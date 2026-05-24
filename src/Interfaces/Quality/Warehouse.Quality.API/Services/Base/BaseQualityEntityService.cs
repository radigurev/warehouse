using AutoMapper;
using Warehouse.Infrastructure.Services;
using Warehouse.Quality.DBModel;

namespace Warehouse.Quality.API.Services.Base;

/// <summary>
/// Intermediate base class for quality domain services. Provides shared access to the quality
/// context and mapper.
/// </summary>
public abstract class BaseQualityEntityService : BaseEntityService<QualityDbContext>
{
    /// <summary>
    /// Initializes a new instance with the specified quality context and mapper.
    /// </summary>
    protected BaseQualityEntityService(QualityDbContext context, IMapper mapper)
        : base(context, mapper)
    {
    }
}
