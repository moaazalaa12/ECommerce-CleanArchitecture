using ECommerce.Application.DTOs.Identity;
using FluentValidation;

namespace ECommerce.Application.Validators
{
    public class ForgotPasswordValidator
    : AbstractValidator<ForgotPasswordDto>
    {
        public ForgotPasswordValidator()
        {
            RuleFor(x => x.Email)
                .NotEmpty()
                .EmailAddress()
                .MaximumLength(256);
        }
    }
}
