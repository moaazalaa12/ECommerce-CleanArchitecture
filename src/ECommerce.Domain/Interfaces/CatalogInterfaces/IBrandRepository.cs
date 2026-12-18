using ECommerce.Domain.Entities.CatalogEntities;
using System;
using System.Collections.Generic;
using System.Text;

namespace ECommerce.Domain.Interfaces.CatalogInterfaces
{
    public interface IBrandRepository : IGenericRepository<Brand>
    {
        Task<bool> ExistsByNameAsync(
           string name,
           Guid? excludeBrandId = null,
           CancellationToken cancellationToken = default);

        Task<bool> HasProductsAsync(
            Guid brandId,
            CancellationToken cancellationToken = default);
    }
}
