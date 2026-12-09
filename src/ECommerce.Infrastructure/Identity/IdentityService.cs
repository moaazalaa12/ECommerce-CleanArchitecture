using Application.Exceptions;
using ECommerce.Application.DTOs.Identity;
using ECommerce.Application.Interfaces.Email;
using ECommerce.Application.Interfaces.Identity;
using ECommerce.Domain.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;
using System.Text;

namespace ECommerce.Infrastructure.Identity;

public class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IValidator<RegisterDto> _registerValidator;
    private readonly IValidator<LoginDto> _loginValidator;
    private readonly IValidator<ForgotPasswordDto> _forgotPasswordValidator;
    private readonly IValidator<ResetPasswordDto> _resetPasswordValidator;
    private readonly IValidator<ResendConfirmationDto> _resendConfirmationValidator;
    private readonly JwtTokenService _jwtTokenService;
    private readonly RefreshTokenService _refreshTokenService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IEmailService _emailService;
    private readonly AuthLinkSettings _authLinkSettings;
    private readonly JwtSettings _jwtSettings;
    private readonly ILogger<IdentityService> _logger;
    private readonly IUnitOfWork _unitOfWork;

    public IdentityService(UserManager<ApplicationUser> userManager, 
                            SignInManager<ApplicationUser> signInManager, 
                            IValidator<RegisterDto> registerValidator, 
                            IValidator<LoginDto> loginValidator, 
                            IUnitOfWork unitOfWork,
                            IOptions<JwtSettings> jwtSettings,
                            JwtTokenService jwtTokenService,
                            RefreshTokenService refreshTokenService,
                            IRefreshTokenRepository refreshTokenRepository,
                            IEmailService emailService,
                            IOptions<AuthLinkSettings> authLinkSettings,
                            ILogger<IdentityService> logger,
                            IValidator<ForgotPasswordDto> forgotPasswordValidator,
                            IValidator<ResetPasswordDto> resetPasswordValidator,
                            IValidator<ResendConfirmationDto> resendConfirmationValidator)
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
        _emailService = emailService;
        _authLinkSettings = authLinkSettings.Value;
        _logger = logger;
        _forgotPasswordValidator = forgotPasswordValidator;
        _resetPasswordValidator = resetPasswordValidator;
        _resendConfirmationValidator = resendConfirmationValidator;
    }

    public async Task<string?> GetUserEmailAsync(Guid userId)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        return user?.Email;
    }   

    public async Task<AuthResponseDto> LoginAsync(
                LoginDto dto,
                CancellationToken cancellationToken = default)
    {
        var user = await ValidateCredentialsAsync(
            dto, cancellationToken);

        var expiresAt = DateTime.UtcNow.AddDays(
            _jwtSettings.RefreshTokenDurationInDays);

        var response = await CreateTokenPairAsync(
            user, expiresAt, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return response;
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

        await TrySendConfirmationEmailAsync(
                    user, cancellationToken);
    }
    public async Task<AuthResponseDto> RefreshAsync(
                RefreshTokenDto dto,
                CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dto.RefreshToken) ||
            dto.RefreshToken.Length != 88)
        {
            throw new UnauthorizedException(
                "Invalid refresh token.");
        }

        var tokenHash = _refreshTokenService
            .HashToken(dto.RefreshToken);

        var storedToken = await _refreshTokenRepository
            .GetByTokenHashAsync(tokenHash, cancellationToken);

        if (storedToken == null || !storedToken.IsActive)
        {
            throw new UnauthorizedException(
                "Invalid refresh token.");
        }

        var user = await _userManager
            .FindByIdAsync(storedToken.UserId.ToString());

        if (user == null ||
            !await _signInManager.CanSignInAsync(user) ||
            await _userManager.IsLockedOutAsync(user) ||
            user.TwoFactorEnabled)
        {
            throw new UnauthorizedException(
                "Unable to refresh session.");
        }

        if (string.IsNullOrWhiteSpace(storedToken.IssuedSecurityStamp) ||
                !string.Equals(
                    storedToken.IssuedSecurityStamp,
                    user.SecurityStamp,
                    StringComparison.Ordinal))
        {
            throw new UnauthorizedException(
                "Invalid refresh token.");
        }

        await _unitOfWork.BeginTransactionAsync(
            cancellationToken);

        try
        {
            var revoked = await _refreshTokenRepository
                .TryRevokeActiveAsync(
                    tokenHash, cancellationToken);

            if (!revoked)
            {
                throw new UnauthorizedException(
                    "Invalid refresh token.");
            }

            var response = await CreateTokenPairAsync(
                user, storedToken.Expires, cancellationToken);

            await _unitOfWork.CommitAsync(cancellationToken);

            return response;
        }
        catch
        {
            await _unitOfWork.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }

    public async Task RevokeAsync(
        RefreshTokenDto dto,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dto.RefreshToken) ||
            dto.RefreshToken.Length != 88)
        {
            throw new BadRequestException(
                "Invalid refresh token.");
        }

        var tokenHash = _refreshTokenService
            .HashToken(dto.RefreshToken);

        await _refreshTokenRepository.TryRevokeActiveAsync(
            tokenHash, cancellationToken);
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

    private async Task<AuthResponseDto> CreateTokenPairAsync(
            ApplicationUser user,
            DateTime refreshTokenExpiresAt,
            CancellationToken cancellationToken)
    {
        var securityStamp = user.SecurityStamp;

        if (string.IsNullOrWhiteSpace(securityStamp))
        {
            throw new UnauthorizedException(
                "Unable to create session.");
        }


        var (accessToken, accessTokenExpiresAt) =
            await _jwtTokenService.GenerateAccessTokenAsync(user);

        var refreshToken = _refreshTokenService.GenerateToken();

        var tokenHash = _refreshTokenService.HashToken(refreshToken);

        var refreshTokenEntity = new RefreshToken
        {
            Token = tokenHash,
            UserId = user.Id,
            Created = DateTime.UtcNow,
            Expires = refreshTokenExpiresAt,
            IssuedSecurityStamp = securityStamp
        };

        await _refreshTokenRepository.AddAsync(
            refreshTokenEntity, cancellationToken);

        return new AuthResponseDto
        {
            AccessToken = accessToken,
            AccessTokenExpiresAtUtc = accessTokenExpiresAt,
            RefreshToken = refreshToken,
            RefreshTokenExpiresAtUtc = refreshTokenEntity.Expires
        };
    }

    private async Task SendConfirmationEmailAsync(
            ApplicationUser user,
            CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var token = await _userManager
            .GenerateEmailConfirmationTokenAsync(user);

        var encodedToken = WebEncoders.Base64UrlEncode(
            Encoding.UTF8.GetBytes(token));

        var confirmationLink = QueryHelpers.AddQueryString(
            _authLinkSettings.EmailConfirmationUrl,
            new Dictionary<string, string?>
            {
                ["userId"] = user.Id.ToString(),
                ["token"] = encodedToken
            });

        var safeName = WebUtility.HtmlEncode(user.FirstName);
        var safeLink = WebUtility.HtmlEncode(confirmationLink);

        var htmlBody = $"""
        <h2>Welcome to E-Commerce, {safeName}!</h2>

        <p>Please confirm your email address
           to activate your account.</p>

        <p>
            <a href="{safeLink}">Confirm Email</a>
        </p>

        <p>This link expires in 24 hours.</p>

        <p>If you did not create this account,
           please ignore this email.</p>
        """;

        await _emailService.SendEmailAsync(
            user.Email!,
            "Confirm your email address",
            htmlBody,
            cancellationToken);
    }

    private async Task TrySendConfirmationEmailAsync(
        ApplicationUser user,
        CancellationToken cancellationToken)
    {
        try
        {
            await SendConfirmationEmailAsync(
                user, cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Confirmation email failed for user {UserId}. " +
                "Error type: {ErrorType}",
                user.Id,
                ex.GetType().Name);
        }
    }

    public async Task ConfirmEmailAsync(
        Guid userId,
        string token,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty ||
            string.IsNullOrWhiteSpace(token) ||
            token.Length > 2048)
        {
            throw new BadRequestException(
                "Invalid confirmation link.");
        }

        var user = await _userManager
            .FindByIdAsync(userId.ToString());

        if (user == null)
        {
            throw new BadRequestException(
                "Invalid confirmation link.");
        }

        string decodedToken;

        try
        {
            decodedToken = Encoding.UTF8.GetString(
                WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            throw new BadRequestException(
                "Invalid confirmation link.");
        }

        var result = await _userManager
            .ConfirmEmailAsync(user, decodedToken);

        if (!result.Succeeded)
        {
            throw new BadRequestException(
                "Invalid or expired confirmation link.");
        }
    }

    public async Task ResendConfirmationAsync(
                     ResendConfirmationDto dto,
                     CancellationToken cancellationToken = default)
    {
        var validationResult = await _resendConfirmationValidator
            .ValidateAsync(dto, cancellationToken);

        if (!validationResult.IsValid)
        {
            throw new BadRequestException(
                string.Join("; ", validationResult.Errors
                    .Select(e => e.ErrorMessage)));
        }

        var user = await _userManager
            .FindByEmailAsync(dto.Email.Trim());

        if (user == null || user.EmailConfirmed)
        {
            return;
        }

        await TrySendConfirmationEmailAsync(
            user, cancellationToken);
    }

    public async Task ForgotPasswordAsync(
            ForgotPasswordDto dto,
            CancellationToken cancellationToken = default)
    {
        var validationResult = await _forgotPasswordValidator
            .ValidateAsync(dto, cancellationToken);

        if (!validationResult.IsValid)
        {
            throw new BadRequestException(
                string.Join(", ", validationResult.Errors
                    .Select(e => e.ErrorMessage)));
        }

        var user = await _userManager
            .FindByEmailAsync(dto.Email.Trim());

        if (user == null || !user.EmailConfirmed)
        {
            return;
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var token = await _userManager
                .GeneratePasswordResetTokenAsync(user);

            var encodedToken = WebEncoders.Base64UrlEncode(
                Encoding.UTF8.GetBytes(token));

            var safeName = WebUtility.HtmlEncode(user.FirstName);
            var safeToken = WebUtility.HtmlEncode(encodedToken);

            var htmlBody = $"""
            <h2>Password Reset Request</h2>

            <p>Hello {safeName},</p>

            <p>We received a request to reset your password.</p>

            <p>Use the following token to reset your password:</p>

            <p><strong>{safeToken}</strong></p>

            <p>This token expires in 24 hours.</p>

            <p>If you did not request a password reset,
               please ignore this email.</p>
            """;

            await _emailService.SendEmailAsync(
                user.Email!,
                "Reset your password",
                htmlBody,
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "Password reset email failed for user {UserId}. " +
                "Error type: {ErrorType}",
                user.Id,
                ex.GetType().Name);
        }
    }


    public async Task ResetPasswordAsync(
        ResetPasswordDto dto,
        CancellationToken cancellationToken = default)
    {
        var validationResult = await _resetPasswordValidator
            .ValidateAsync(dto, cancellationToken);

        if (!validationResult.IsValid)
        {
            throw new BadRequestException(
                string.Join(", ", validationResult.Errors
                    .Select(e => e.ErrorMessage)));
        }

        var user = await _userManager
            .FindByEmailAsync(dto.Email.Trim());

        if (user == null || !user.EmailConfirmed)
        {
            throw new BadRequestException(
                "Invalid password reset request.");
        }

        string decodedToken;

        try
        {
            decodedToken = Encoding.UTF8.GetString(
                WebEncoders.Base64UrlDecode(dto.Token));
        }
        catch (FormatException)
        {
            throw new BadRequestException(
                "Invalid password reset token.");
        }

        await _unitOfWork.BeginTransactionAsync(
            cancellationToken);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await _userManager.ResetPasswordAsync(
                user,
                decodedToken,
                dto.NewPassword);

            if (!result.Succeeded)
            {
                throw new BadRequestException(
                    "Invalid or expired reset token, " +
                    "or password does not meet the requirements.");
            }

            await _refreshTokenRepository.RevokeAllByUserIdAsync(
                user.Id,
                cancellationToken);

            await _unitOfWork.CommitAsync(cancellationToken);
        }
        catch
        {
            await _unitOfWork.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }
}
