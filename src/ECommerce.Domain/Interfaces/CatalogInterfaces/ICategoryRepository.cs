using ECommerce.Domain.Entities.CatalogEntities;
using System;
using System.Collections.Generic;
using System.Text;

namespace ECommerce.Domain.Interfaces.CatalogInterfaces
{
    public interface ICategoryRepository : IGenericRepository<Category>
    {
        Task<bool> ExistsByNameAsync(
            string name,
            Guid? parentCategoryId,
            Guid? excludeCategoryId = null,
            CancellationToken cancellationToken = default);

        Task<bool> HasSubCategoriesAsync(
            Guid categoryId,
            CancellationToken cancellationToken = default);

        Task<bool> HasProductsAsync(
            Guid categoryId,
            CancellationToken cancellationToken = default);
    }
}
