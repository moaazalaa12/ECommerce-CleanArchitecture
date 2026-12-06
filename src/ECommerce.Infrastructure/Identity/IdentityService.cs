using Application.Exceptions;
using ECommerce.Application.DTOs.Identity;
using ECommerce.Application.Interfaces.Identity;
using ECommerce.Domain.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace ECommerce.Infrastructure.Identity;

public class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IValidator<RegisterDto> _registerValidator;

    private readonly IUnitOfWork _unitOfWork;

    public IdentityService(UserManager<ApplicationUser> userManager, IValidator<RegisterDto> registerValidator, IUnitOfWork unitOfWork)
    {
        _userManager = userManager;
        _registerValidator = registerValidator;
        _unitOfWork = unitOfWork;
    }

    public async Task<string?> GetUserEmailAsync(Guid userId)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        return user?.Email;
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
}
