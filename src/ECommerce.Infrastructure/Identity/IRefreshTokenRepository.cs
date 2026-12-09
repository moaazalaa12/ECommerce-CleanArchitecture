using ECommerce.Domain.Interfaces;

namespace ECommerce.Infrastructure.Identity
{
    public interface IRefreshTokenRepository : IGenericRepository<RefreshToken>
    {
        Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
        Task<bool> TryRevokeActiveAsync(
                string tokenHash,
                CancellationToken cancellationToken = default);

        Task<int> RevokeAllByUserIdAsync(
                Guid userId,
                CancellationToken cancellationToken = default);
    }
}
