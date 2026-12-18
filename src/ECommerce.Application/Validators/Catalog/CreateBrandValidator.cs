using ECommerce.Application.DTOs.Brands;
using FluentValidation;

namespace ECommerce.Application.Validators.Catalog
{
    public class CreateBrandValidator
        : AbstractValidator<CreateBrandDto>
    {
        public CreateBrandValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .MaximumLength(100);

            RuleFor(x => x.Description)
                .MaximumLength(500);
        }
    }
}
