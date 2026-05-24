using AutoMapper;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Quality;

namespace Warehouse.Mapping.Profiles.Quality;

/// <summary>
/// AutoMapper profile for mapping quality domain entities to DTOs.
/// </summary>
public sealed class QualityMappingProfile : Profile
{
    /// <summary>
    /// Initializes mapping configurations for all quality entity-to-DTO pairs.
    /// </summary>
    public QualityMappingProfile()
    {
        CreateMap<QualityTest, QualityTestDto>();
        CreateMap<InspectionOrder, InspectionOrderDto>();
        CreateMap<InspectionOrder, InspectionOrderDetailDto>()
            .ForMember(dest => dest.Lines, opt => opt.MapFrom(src => src.Lines));
        CreateMap<InspectionLine, InspectionLineDto>();
        CreateMap<TestExecution, TestExecutionDto>();
        CreateMap<QualityHold, QualityHoldDto>();
        CreateMap<QualityEvent, QualityEventDto>();
    }
}
