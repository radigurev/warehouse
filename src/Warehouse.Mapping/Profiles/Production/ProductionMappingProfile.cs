using AutoMapper;
using Warehouse.Production.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Production;

namespace Warehouse.Mapping.Profiles.Production;

/// <summary>
/// AutoMapper profile for mapping production domain entities to DTOs.
/// </summary>
public sealed class ProductionMappingProfile : Profile
{
    /// <summary>
    /// Initializes mapping configurations for all production entity-to-DTO pairs.
    /// </summary>
    public ProductionMappingProfile()
    {
        CreateMap<WorkCenter, WorkCenterDto>();

        CreateMap<ProductionOrder, ProductionOrderDto>();

        CreateMap<ProductionOrder, ProductionOrderDetailDto>()
            .ForMember(
                dest => dest.WorkCenterName,
                opt => opt.MapFrom(src => src.WorkCenter != null ? src.WorkCenter.Name : string.Empty))
            .ForMember(
                dest => dest.Lines,
                opt => opt.MapFrom(src => src.Lines));

        CreateMap<ProductionOrderLine, ProductionOrderLineDto>();

        CreateMap<MaterialConsumption, MaterialConsumptionDto>();

        CreateMap<ProductionOutput, ProductionOutputDto>();

        CreateMap<ProductionEvent, ProductionEventDto>();
    }
}
