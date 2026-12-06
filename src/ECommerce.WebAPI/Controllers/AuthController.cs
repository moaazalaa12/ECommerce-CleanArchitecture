using ECommerce.Application.DTOs.Identity;
using ECommerce.Application.Interfaces.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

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
    public async Task<IActionResult> Register(
        [FromBody] RegisterDto dto,
        CancellationToken cancellationToken)
    {
        await _identityService.RegisterAsync(
            dto, cancellationToken);

        return Ok(new
        {
            message = "Account registered successfully."
        });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _identityService.LoginAsync(
            dto, cancellationToken);

        return Ok(result);
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(
        [FromBody] RefreshTokenDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _identityService.RefreshAsync(
            dto, cancellationToken);

        return Ok(result);
    }

    [HttpPost("revoke")]
    public async Task<IActionResult> Revoke(
        [FromBody] RefreshTokenDto dto,
        CancellationToken cancellationToken)
    {
        await _identityService.RevokeAsync(
            dto, cancellationToken);

        return NoContent();
    }
}