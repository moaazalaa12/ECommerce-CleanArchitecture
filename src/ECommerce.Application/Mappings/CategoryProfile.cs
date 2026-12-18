using AutoMapper;
using ECommerce.Application.DTOs.Categories;
using ECommerce.Domain.Entities.CatalogEntities;

namespace ECommerce.Application.Mappings
{
    public class CategoryProfile : Profile
    {
        public CategoryProfile()
        {
            CreateMap<CreateCategoryDto, Category>(MemberList.Source);

            CreateMap<UpdateCategoryDto, Category>(MemberList.Source);

            CreateMap<Category, CategoryDto>();
        }
    }
}
