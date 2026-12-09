using ECommerce.Domain.Interfaces;
using ECommerce.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ECommerce.Infrastructure.Persistence.Seeders
{
    public class AdminSeeder
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IUnitOfWork _unitOfWork;
        private readonly AdminSeedSettings _settings;
        private readonly ILogger<AdminSeeder> _logger;

        public AdminSeeder(
            UserManager<ApplicationUser> userManager,
            IUnitOfWork unitOfWork,
            IOptions<AdminSeedSettings> settings,
            ILogger<AdminSeeder> logger)
        {
            _userManager = userManager;
            _unitOfWork = unitOfWork;
            _settings = settings.Value;
            _logger = logger;
        }

        public async Task SeedAsync(
            CancellationToken cancellationToken = default)
        {
            if (!_settings.Enabled)
                return;

            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(_settings.Email))
            {
                throw new InvalidOperationException(
                    "Admin seed email is missing.");
            }

            var email = _settings.Email.Trim();

            var existingUser = await _userManager
                .FindByEmailAsync(email);

            if (existingUser != null)
            {
                if (!await _userManager.IsInRoleAsync(
                    existingUser, "Admin"))
                {
                    throw new InvalidOperationException(
                        "The configured admin account already exists " +
                        "without the Admin role.");
                }

                return;
            }

            if (string.IsNullOrWhiteSpace(_settings.Password))
            {
                throw new InvalidOperationException(
                    "Admin seed password is missing.");
            }

            var admin = new ApplicationUser
            {
                FirstName = "System",
                LastName = "Admin",
                Email = email,
                UserName = email,
                EmailConfirmed = true
            };

            await _unitOfWork.BeginTransactionAsync(
                cancellationToken);

            try
            {
                var createResult = await _userManager
                    .CreateAsync(admin, _settings.Password);

                if (!createResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "Failed to create admin account: " +
                        string.Join(", ", createResult.Errors
                            .Select(e => e.Code)));
                }

                var roleResult = await _userManager
                    .AddToRoleAsync(admin, "Admin");

                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "Failed to assign Admin role: " +
                        string.Join(", ", roleResult.Errors
                            .Select(e => e.Code)));
                }

                await _unitOfWork.CommitAsync(
                    cancellationToken);
            }
            catch
            {
                await _unitOfWork.RollbackAsync(
                    CancellationToken.None);

                throw;
            }

            _logger.LogInformation(
                "Admin account seeded successfully.");
        }
    }
}
