namespace ECommerce.Application.Interfaces.Images
{
    public record ImageUploadFile(
        Stream Content,
        string FileName);
}
