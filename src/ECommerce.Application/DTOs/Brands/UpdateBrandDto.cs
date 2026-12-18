namespace ECommerce.Application.DTOs.Brands
{
    public class UpdateBrandDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool? IsActive { get; set; }
    }
}
