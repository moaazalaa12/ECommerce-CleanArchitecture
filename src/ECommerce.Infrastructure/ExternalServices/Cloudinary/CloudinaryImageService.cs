using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using ECommerce.Application.Interfaces.Images;
using ECommerce.Application.Validators.Common;
using Microsoft.Extensions.Options;
using System.Net;
using CloudinaryClient = CloudinaryDotNet.Cloudinary;
using ImageUploadResult =
    ECommerce.Application.Interfaces.Images.ImageUploadResult;

namespace ECommerce.Infrastructure.ExternalServices.Cloudinary
{
    public class CloudinaryImageService : IImageService
    {
        private readonly CloudinaryClient _cloudinary;
        public CloudinaryImageService(IOptions<CloudinarySettings> options)
        {
            var settings = options.Value;

            var account = new Account(
                settings.CloudName,
                settings.ApiKey,
                settings.ApiSecret);

            _cloudinary = new CloudinaryClient(account);
            _cloudinary.Api.Secure = true; // Ensure secure URLs (use HTTPS)
        }
        public async Task DeleteImageAsync(string publicId, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(publicId);
            cancellationToken.ThrowIfCancellationRequested();

            var deletionParams = new DeletionParams(publicId)
            {
                ResourceType = ResourceType.Image,
                Invalidate = true // Invalidate the cached version of the image
            };

            var result = await _cloudinary.DestroyAsync(deletionParams);

            if (result.Error is not null
                || result.StatusCode != HttpStatusCode.OK
                || (result.Result != "ok" && result.Result != "not found"))
            {
                throw new InvalidOperationException(
                    "Failed to delete image from Cloudinary.");
            }
        }

        public async Task<ImageUploadResult> UploadImageAsync(Stream stream, string fileName, string folder, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
            ArgumentException.ThrowIfNullOrWhiteSpace(folder);

            if (!stream.CanRead)
            {
                throw new ArgumentException(
                    "Image stream must be readable.",
                    nameof(stream));
            }

            cancellationToken.ThrowIfCancellationRequested();

            await ImageFileValidator.ValidateAsync(
                                    stream,
                                    fileName,
                                    cancellationToken);

            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(
                        Path.GetFileName(fileName), stream),
                AssetFolder = folder,
                PublicId = Guid.NewGuid().ToString("N"), // Generate a unique public ID
                AllowedFormats = new[] { "jpg", "jpeg", "png", "webp" },
                Overwrite = false
            };

            var result = await _cloudinary.UploadAsync(uploadParams, cancellationToken);

            if (result.Error is not null
                || result.StatusCode != HttpStatusCode.OK
                || result.SecureUrl is null
                || string.IsNullOrWhiteSpace(result.PublicId))
            {
                throw new InvalidOperationException(
                            "Failed to upload image to Cloudinary.");
            }

            return new ImageUploadResult(
                Url: result.SecureUrl.ToString(),
                PublicId: result.PublicId
            );
        }
    }
}
