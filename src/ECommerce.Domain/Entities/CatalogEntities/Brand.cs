using ECommerce.Domain.Common;

namespace ECommerce.Domain.Entities.CatalogEntities;

public class Brand : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? LogoUrl { get; set; }
    public string? LogoPublicId { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = null!;

    // Navigation Property
    public ICollection<Product> Products { get; set; } = new List<Product>();
}