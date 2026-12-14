using ECommerce.Domain.Common;

namespace ECommerce.Domain.Entities.CatalogEntities;

public class Category : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public string? ImagePublicId { get; set; }
    public Guid? ParentCategoryId { get; set; }
    public byte[] RowVersion { get; set; } = null!;

    // Navigation Properties
    public Category? ParentCategory { get; set; }
    public ICollection<Category> SubCategories { get; set; } = new List<Category>();
    public ICollection<Product> Products { get; set; } = new List<Product>();
}