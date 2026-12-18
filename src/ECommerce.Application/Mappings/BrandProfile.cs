using AutoMapper;
using ECommerce.Application.DTOs.Brands;
using ECommerce.Domain.Entities.CatalogEntities;

namespace ECommerce.Application.Mappings
{
    public class BrandProfile : Profile
    {
        public BrandProfile()
        {
            CreateMap<CreateBrandDto, Brand>(MemberList.Source);

            CreateMap<UpdateBrandDto, Brand>(MemberList.Source)
                .ForMember(dest => dest.IsActive, opt =>
                {
                    opt.PreCondition(src => src.IsActive.HasValue);
                    opt.MapFrom(src => src.IsActive.GetValueOrDefault());
                });

            CreateMap<Brand, BrandDto>();
        }
    }
}
