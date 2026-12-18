using ECommerce.Application.DTOs.Brands;
using ECommerce.Application.Interfaces.Images;

namespace ECommerce.Application.Interfaces.Catalog
{
    public interface IBrandService
    {
        Task<IReadOnlyList<BrandDto>> GetAllBrandsAsync(
            bool includeInactive = false,
            CancellationToken cancellationToken = default);

        Task<BrandDto> GetBrandByIdAsync(
            Guid brandId,
            bool includeInactive = false,
            CancellationToken cancellationToken = default);

        Task<BrandDto> CreateBrandAsync(
            CreateBrandDto dto,
            ImageUploadFile? logo = null,
            CancellationToken cancellationToken = default);

        Task<BrandDto> UpdateBrandAsync(
            Guid brandId,
            UpdateBrandDto dto,
            ImageUploadFile? logo = null,
            CancellationToken cancellationToken = default);

        Task DeleteBrandAsync(
            Guid brandId,
            CancellationToken cancellationToken = default);

        Task DeleteBrandLogoAsync(
            Guid brandId,
            CancellationToken cancellationToken = default);
    }
}
