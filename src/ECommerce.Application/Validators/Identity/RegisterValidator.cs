using ECommerce.Application.DTOs.Identity;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Text;

namespace ECommerce.Application.Validators.Identity
{
    public class RegisterValidator : AbstractValidator<RegisterDto>
    {
        public RegisterValidator()
        {
            RuleFor(r => r.FirstName)
                .NotEmpty()
                .MaximumLength(100);

            RuleFor(r => r.LastName)
                .NotEmpty()
                .MaximumLength(100);

            RuleFor(r => r.Email)
                .NotEmpty()
                .EmailAddress()
                .MaximumLength(256);

            RuleFor(r => r.Password)
                .NotEmpty()
                .MinimumLength(8)
                .MaximumLength(128);


        }
    }
}
