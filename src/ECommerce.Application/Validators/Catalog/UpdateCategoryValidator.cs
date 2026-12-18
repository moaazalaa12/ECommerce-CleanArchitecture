using ECommerce.Application.DTOs.Categories;
using FluentValidation;

namespace ECommerce.Application.Validators.Catalog
{
    public class UpdateCategoryValidator
    : AbstractValidator<UpdateCategoryDto>
    {
        public UpdateCategoryValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .MaximumLength(100);

            RuleFor(x => x.Description)
                .MaximumLength(500);

            RuleFor(x => x.ParentCategoryId)
                .Must(id => !id.HasValue || id.Value != Guid.Empty)
                .WithMessage("Parent category ID must not be empty.");
        }
    }
}
