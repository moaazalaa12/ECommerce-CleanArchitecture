using ECommerce.Domain.Entities.CatalogEntities;
using ECommerce.Domain.Interfaces.CatalogInterfaces;
using ECommerce.Infrastructure.Persistence.DbContext;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Repositories.CatalogRepositories
{
    public class CategoryRepository
    : GenericRepository<Category>, ICategoryRepository
    {
        public CategoryRepository(ApplicationDbContext context)
            : base(context)
        {
        }

        public async Task<bool> ExistsByNameAsync(
            string name,
            Guid? parentCategoryId,
            Guid? excludeCategoryId = null,
            CancellationToken cancellationToken = default)
        {
            return await _dbSet.AnyAsync(
                c => c.Name == name
                    && c.ParentCategoryId == parentCategoryId
                    && (!excludeCategoryId.HasValue
                        || c.Id != excludeCategoryId.Value),
                cancellationToken);
        }

        public async Task<bool> HasSubCategoriesAsync(
            Guid categoryId,
            CancellationToken cancellationToken = default)
        {
            return await _dbSet.AnyAsync(
                c => c.ParentCategoryId == categoryId,
                cancellationToken);
        }

        public async Task<bool> HasProductsAsync(
            Guid categoryId,
            CancellationToken cancellationToken = default)
        {
            return await _dbContext.Products.AnyAsync(
                p => p.CategoryId == categoryId,
                cancellationToken);
        }
    }
}
