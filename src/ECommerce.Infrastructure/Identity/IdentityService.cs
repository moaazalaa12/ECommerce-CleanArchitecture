using Application.Exceptions;
using ECommerce.Application.DTOs.Identity;
using ECommerce.Application.Interfaces.Identity;
using ECommerce.Domain.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace ECommerce.Infrastructure.Identity;

public class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IValidator<RegisterDto> _registerValidator;
    private readonly IValidator<LoginDto> _loginValidator;

    private readonly JwtTokenService _jwtTokenService;
    private readonly RefreshTokenService _refreshTokenService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;

    private readonly JwtSettings _jwtSettings;
    private readonly IUnitOfWork _unitOfWork;

    public IdentityService(UserManager<ApplicationUser> userManager, 
                            SignInManager<ApplicationUser> signInManager, 
                            IValidator<RegisterDto> registerValidator, 
                            IValidator<LoginDto> loginValidator, 
                            IUnitOfWork unitOfWork,
                            IOptions<JwtSettings> jwtSettings,
                            JwtTokenService jwtTokenService,
                            RefreshTokenService refreshTokenService,
                            IRefreshTokenRepository refreshTokenRepository)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
        _unitOfWork = unitOfWork;
        _jwtSettings = jwtSettings.Value;
        _jwtTokenService = jwtTokenService;
        _refreshTokenService = refreshTokenService;
        _refreshTokenRepository = refreshTokenRepository;
    }

    public async Task<string?> GetUserEmailAsync(Guid userId)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        return user?.Email;
    }

    public async Task<AuthResponseDto> LoginAsync(LoginDto dto, CancellationToken cancellationToken = default)
    {
        // 1. Validate user credentials
        var user = await ValidateCredentialsAsync(
            dto, cancellationToken);

        // 2. Generate access token
        var (accessToken, accessTokenExpiresAt) =
            await _jwtTokenService.GenerateAccessTokenAsync(user);

        // 3. Generate refresh token
        var refreshToken = _refreshTokenService.GenerateToken();

        // 4. Hash refresh token
        var tokenHash = _refreshTokenService.HashToken(refreshToken);

        var now = DateTime.UtcNow;

        // 5. Create refresh token entity
        var refreshTokenEntity = new RefreshToken
        {
            Token = tokenHash,
            UserId = user.Id,
            Created = now,
            Expires = now.AddDays(
                _jwtSettings.RefreshTokenDurationInDays)
        };

        // 6. Save refresh token hash
        await _refreshTokenRepository.AddAsync(
            refreshTokenEntity, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // 7. Return authentication response
        return new AuthResponseDto
        {
            AccessToken = accessToken,
            AccessTokenExpiresAtUtc = accessTokenExpiresAt,

            RefreshToken = refreshToken,
            RefreshTokenExpiresAtUtc = refreshTokenEntity.Expires
        };
    }

    public async Task RegisterAsync(RegisterDto dto, CancellationToken cancellationToken = default)
    {
        var validationResult = await _registerValidator.ValidateAsync(dto, cancellationToken);

        if(!validationResult.IsValid)
        {
            throw new BadRequestException(
               string.Join("; ",
                   validationResult.Errors
                       .Select(e => e.ErrorMessage)));
        }


        var Email = dto.Email.Trim();

        var existingUser = await _userManager.FindByEmailAsync(Email);

        if(existingUser != null)
        {
            throw new ConflictException(
                            "An account with this email already exists.");
        }

        var user = new ApplicationUser
        {
            UserName = Email,
            Email = Email,
            FirstName = dto.FirstName.Trim(),
            LastName = dto.LastName.Trim()
        };

        await _unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            var createResult = await _userManager.CreateAsync(user, dto.Password);

            if(!createResult.Succeeded)
            {
                throw new BadRequestException(
                  string.Join("; ",
                      createResult.Errors
                          .Select(e => e.Description)));
            }

            var roleResult = await _userManager.AddToRoleAsync(user, "Customer");

            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    "Failed to assign the customer role.");
            }

            await _unitOfWork.CommitAsync(cancellationToken);

        }
        catch
        {
            await _unitOfWork.RollbackAsync(CancellationToken.None);
            throw;
        }

    }

    private async Task<ApplicationUser> ValidateCredentialsAsync(LoginDto dto, CancellationToken cancellationToken = default)
    {
        var validationResult = await _loginValidator.ValidateAsync(dto, cancellationToken);

        if(!validationResult.IsValid)
        {
            throw new BadRequestException(
               string.Join("; ",
                   validationResult.Errors
                       .Select(e => e.ErrorMessage)));
        }

        var user = await _userManager.FindByEmailAsync(dto.Email);

        if(user == null)
        {
            throw new UnauthorizedException(
                "Unable to sign in with the provided credentials.");
        }

        var result = await _signInManager
               .CheckPasswordSignInAsync(
                   user,
                   dto.Password,
                   lockoutOnFailure: true);

        if (!result.Succeeded || user.TwoFactorEnabled)
        {
            throw new UnauthorizedException(
                "Unable to sign in with the provided credentials.");
        }

        return user;
    }
}
