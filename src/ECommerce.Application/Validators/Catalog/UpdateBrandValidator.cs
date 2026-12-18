using ECommerce.Application.DTOs.Brands;
using FluentValidation;

namespace ECommerce.Application.Validators.Catalog
{
    public class UpdateBrandValidator
        : AbstractValidator<UpdateBrandDto>
    {
        public UpdateBrandValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .MaximumLength(100);

            RuleFor(x => x.Description)
                .MaximumLength(500);
        }
    }
}
