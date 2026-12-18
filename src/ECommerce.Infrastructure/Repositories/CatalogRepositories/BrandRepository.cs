using ECommerce.Domain.Entities.CatalogEntities;
using ECommerce.Domain.Interfaces.CatalogInterfaces;
using ECommerce.Infrastructure.Persistence.DbContext;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Repositories.CatalogRepositories
{
    public class BrandRepository
        : GenericRepository<Brand>, IBrandRepository
    {
        public BrandRepository(ApplicationDbContext context)
            : base(context)
        {
        }

        public async Task<bool> ExistsByNameAsync(
            string name,
            Guid? excludeBrandId = null,
            CancellationToken cancellationToken = default)
        {
            return await _dbSet.AnyAsync(
                b => b.Name == name
                    && (!excludeBrandId.HasValue
                        || b.Id != excludeBrandId.Value),
                cancellationToken);
        }

        public async Task<bool> HasProductsAsync(
            Guid brandId,
            CancellationToken cancellationToken = default)
        {
            return await _dbContext.Products.AnyAsync(
                p => p.BrandId == brandId,
                cancellationToken);
        }
    }
}
