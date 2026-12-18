namespace ECommerce.Application.Interfaces.Images
{
    public record ImageUploadResult(
        string Url,
        string PublicId
    );
}
