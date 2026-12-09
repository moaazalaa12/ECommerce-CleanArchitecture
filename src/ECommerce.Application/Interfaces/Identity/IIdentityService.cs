using ECommerce.Application.DTOs.Identity;

namespace ECommerce.Application.Interfaces.Identity;

public interface IIdentityService
{
    Task<string?> GetUserEmailAsync(Guid userId);
    Task RegisterAsync(
        RegisterDto dto,
        CancellationToken cancellationToken = default);
    Task<AuthResponseDto> LoginAsync(
        LoginDto dto,
        CancellationToken cancellationToken = default);

    Task<AuthResponseDto> RefreshAsync(
                        RefreshTokenDto dto,
                        CancellationToken cancellationToken = default);

    Task RevokeAsync(
        RefreshTokenDto dto,
        CancellationToken cancellationToken = default);

    Task ConfirmEmailAsync(
        Guid userId,
        string token,
        CancellationToken cancellationToken = default);

    Task ResendConfirmationAsync(
        ResendConfirmationDto dto,
        CancellationToken cancellationToken = default);

    Task ForgotPasswordAsync(
        ForgotPasswordDto dto,
        CancellationToken cancellationToken = default);

    Task ResetPasswordAsync(
        ResetPasswordDto dto,
        CancellationToken cancellationToken = default);
}