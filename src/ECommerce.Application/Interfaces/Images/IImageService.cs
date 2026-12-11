namespace ECommerce.Application.Interfaces.Images
{
    public interface IImageService
    {
        Task<ImageUploadResult> UploadImageAsync(
            Stream stream,
            string fileName,
            string folder,
            CancellationToken cancellationToken = default);

        Task DeleteImageAsync(
            string publicId,
            CancellationToken cancellationToken = default);
    }
}
