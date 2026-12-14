using ECommerce.Application.DTOs.Categories;
using ECommerce.Application.Interfaces.Images;

namespace ECommerce.Application.Interfaces.Categories
{
    public interface ICategoryService
    {
        Task<IReadOnlyList<CategoryDto>> GetAllCategoriesAsync(
            CancellationToken cancellationToken = default);

        Task<CategoryDto> GetCategoryByIdAsync(
            Guid categoryId,
            CancellationToken cancellationToken = default);

        Task<CategoryDto> CreateCategoryAsync(
            CreateCategoryDto dto,
            ImageUploadFile? image = null,
            CancellationToken cancellationToken = default);

        Task<CategoryDto> UpdateCategoryAsync(
            Guid categoryId,
            UpdateCategoryDto dto,
            ImageUploadFile? image = null,
            CancellationToken cancellationToken = default);

        Task DeleteCategoryAsync(
            Guid categoryId,
            CancellationToken cancellationToken = default);

        Task DeleteCategoryImageAsync(
            Guid categoryId,
            CancellationToken cancellationToken = default);
    }
}
