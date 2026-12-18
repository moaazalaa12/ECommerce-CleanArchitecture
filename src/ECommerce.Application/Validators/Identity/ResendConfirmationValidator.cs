using ECommerce.Application.DTOs.Identity;
using FluentValidation;

namespace ECommerce.Application.Validators.Identity
{
    public class ResendConfirmationValidator
        : AbstractValidator<ResendConfirmationDto>
    {
        public ResendConfirmationValidator()
        {
            RuleFor(x => x.Email)
                .NotEmpty()
                .EmailAddress()
                .MaximumLength(256);
        }
    }
}
