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
            return await _dbSet.FirstOrDefaultAsync(rt => rt.Token == tokenHash, cancellationToken);
        }
    }
}
