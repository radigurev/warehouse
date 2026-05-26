using AutoMapper;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Responses.Quality;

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
        CreateMap<QualityHold, ActiveHoldSummary>()
            .ForMember(dest => dest.HoldId, opt => opt.MapFrom(src => src.Id))
            .ForMember(dest => dest.ReasonCode, opt => opt.MapFrom(src => src.Reason));
        CreateMap<QualityEvent, QualityEventDto>();
        CreateMap<ProductQualityTestRequirement, ProductQualityTestRequirementDto>()
            .ForMember(dest => dest.QualityTestCode, opt => opt.MapFrom(src => src.QualityTest.Code))
            .ForMember(dest => dest.QualityTestName, opt => opt.MapFrom(src => src.QualityTest.Name));
    }
}
