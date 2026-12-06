using ECommerce.Application.DTOs.Identity;

namespace ECommerce.Application.Interfaces.Identity;

public interface IIdentityService
{
    Task<string?> GetUserEmailAsync(Guid userId);
    Task RegisterAsync(
        RegisterDto dto,
        CancellationToken cancellationToken = default);
    Task<Guid> ValidateCredentialsAsync(
        LoginDto dto,
        CancellationToken cancellationToken = default);
}