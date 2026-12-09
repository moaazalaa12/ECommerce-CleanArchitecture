using ECommerce.Application.DTOs.Identity;
using ECommerce.Application.Interfaces.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ECommerce.WebAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AuthController : ControllerBase
{
    private readonly IIdentityService _identityService;

    public AuthController(IIdentityService identityService)
    {
        _identityService = identityService;
    }

    [HttpPost("register")]
    [EnableRateLimiting("auth-email")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterDto dto,
        CancellationToken cancellationToken)
    {
        await _identityService.RegisterAsync(
            dto, cancellationToken);

        return Ok(new
        {
            message = "Account registered successfully. " +
              "Please check your email for confirmation."
        });
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth-login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _identityService.LoginAsync(
            dto, cancellationToken);

        return Ok(result);
    }

    [HttpPost("refresh")]
    [EnableRateLimiting("auth-token")]
    public async Task<IActionResult> Refresh(
        [FromBody] RefreshTokenDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _identityService.RefreshAsync(
            dto, cancellationToken);

        return Ok(result);
    }

    [HttpPost("revoke")]
    [EnableRateLimiting("auth-token")]
    public async Task<IActionResult> Revoke(
        [FromBody] RefreshTokenDto dto,
        CancellationToken cancellationToken)
    {
        await _identityService.RevokeAsync(
            dto, cancellationToken);

        return NoContent();
    }

    [HttpGet("confirm-email")]
    [EnableRateLimiting("auth-verification")]
    public async Task<IActionResult> ConfirmEmail(
    [FromQuery] Guid userId,
    [FromQuery] string token,
    CancellationToken cancellationToken)
    {
        await _identityService.ConfirmEmailAsync(
            userId, token, cancellationToken);

        return Ok(new
        {
            message = "Email confirmed successfully."
        });
    }

    [HttpPost("resend-confirmation")]
    [EnableRateLimiting("auth-email")]
    public async Task<IActionResult> ResendConfirmation(
        [FromBody] ResendConfirmationDto dto,
        CancellationToken cancellationToken)
    {
        await _identityService.ResendConfirmationAsync(
            dto, cancellationToken);

        return Ok(new
        {
            message = "If the account requires confirmation, " +
                      "a confirmation email will be requested."
        });
    }


    [HttpPost("forgot-password")]
    [EnableRateLimiting("auth-email")]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordDto dto,
        CancellationToken cancellationToken)
    {
        await _identityService.ForgotPasswordAsync(
            dto, cancellationToken);

        return Ok(new
        {
            message = "If the account is eligible, " +
                      "a password reset email will be requested."
        });
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting("auth-verification")]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordDto dto,
        CancellationToken cancellationToken)
    {
        await _identityService.ResetPasswordAsync(
            dto, cancellationToken);

        return Ok(new
        {
            message = "Password reset successfully. " +
                      "Please log in again."
        });
    }
}