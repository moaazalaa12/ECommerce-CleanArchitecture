using ECommerce.Application.DTOs.Identity;
using FluentValidation;

namespace ECommerce.Application.Validators.Identity
{
    public class ResetPasswordValidator
    : AbstractValidator<ResetPasswordDto>
    {
        public ResetPasswordValidator()
        {
            RuleFor(x => x.Email)
                .NotEmpty()
                .EmailAddress()
                .MaximumLength(256);

            RuleFor(x => x.Token)
                .NotEmpty()
                .MaximumLength(2048);

            RuleFor(x => x.NewPassword)
                .NotEmpty()
                .MinimumLength(8)
                .MaximumLength(128);
        }
    }
}
