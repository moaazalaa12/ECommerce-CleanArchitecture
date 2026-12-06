using ECommerce.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace ECommerce.Infrastructure.Identity
{
    public interface IRefreshTokenRepository : IGenericRepository<RefreshToken>
    {
        Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
        Task<bool> TryRevokeActiveAsync(
                string tokenHash,
                CancellationToken cancellationToken = default);
    }
}
