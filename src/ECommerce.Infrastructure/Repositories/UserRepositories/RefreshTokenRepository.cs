using ECommerce.Infrastructure.Identity;
using ECommerce.Infrastructure.Persistence.DbContext;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Repositories.UserRepositories
{
    public class RefreshTokenRepository : GenericRepository<RefreshToken>, IRefreshTokenRepository
    {
        public RefreshTokenRepository(ApplicationDbContext context) : base(context)
        {
        }

        public async Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, 
                                                CancellationToken cancellationToken = default)
        {
            return await _dbSet
                        .AsNoTracking()
                        .FirstOrDefaultAsync(rt => rt.Token == tokenHash, cancellationToken);
        }


        public async Task<bool> TryRevokeActiveAsync(
                        string tokenHash,
                        CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow;

            var affectedRows = await _dbSet
                                    .Where(rt =>
                                        rt.Token == tokenHash &&
                                        rt.Revoked == null &&
                                        rt.Expires > now &&
                                        !rt.IsDeleted)
                                    .ExecuteUpdateAsync(setters => setters
                                        .SetProperty(rt => rt.Revoked, (DateTime?)now)
                                        .SetProperty(rt => rt.UpdatedAt, (DateTime?)now),
                                    cancellationToken);

            return affectedRows == 1;
        }

        public async Task<int> RevokeAllByUserIdAsync(
                    Guid userId,
                    CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow;

            return await _dbSet
                        .Where(rt =>
                            rt.UserId == userId &&
                            rt.Revoked == null &&
                            rt.Expires > now &&
                            !rt.IsDeleted)
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(rt => rt.Revoked, (DateTime?)now)
                            .SetProperty(rt => rt.UpdatedAt, (DateTime?)now),
                            cancellationToken);
        }
    }
}
