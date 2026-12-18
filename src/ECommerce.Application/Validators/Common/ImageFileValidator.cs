using Application.Exceptions;

namespace ECommerce.Application.Validators.Common
{
    public static class ImageFileValidator
    {
        public const long MaxFileSize = 5 * 1024 * 1024; // 5 MB

        public static async Task ValidateAsync(
            Stream stream,
            string fileName,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

            if (!stream.CanRead || !stream.CanSeek)
            {
                throw new ArgumentException(
                    "Image stream must be readable and seekable.",
                    nameof(stream));
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Validate file size
            if (stream.Length == 0)
            {
                throw new BadRequestException(
                    "Image file is empty.");
            }

            if (stream.Length > MaxFileSize)
            {
                throw new BadRequestException(
                    "Image size must not exceed 5 MB.");
            }

            // Validate file extension
            var extension = Path.GetExtension(fileName)
                .ToLowerInvariant();

            if (extension is not (".jpg" or ".jpeg"
                or ".png" or ".webp"))
            {
                throw new BadRequestException(
                    "Only JPG, JPEG, PNG and WebP images are allowed.");
            }

            // Read file signature
            var header = new byte[12];

            stream.Position = 0;

            try
            {
                var bytesRead = await stream.ReadAtLeastAsync(
                    header.AsMemory(),
                    header.Length,
                    throwOnEndOfStream: false,
                    cancellationToken: cancellationToken);

                if (bytesRead < header.Length ||
                    !HasValidSignature(extension, header))
                {
                    throw new BadRequestException(
                        "Invalid image file content.");
                }
            }
            finally
            {
                stream.Position = 0;
            }
        }

        private static bool HasValidSignature(
            string extension,
            byte[] header)
        {
            return extension switch
            {
                ".jpg" or ".jpeg" =>
                    header[0] == 0xFF &&
                    header[1] == 0xD8 &&
                    header[2] == 0xFF,

                ".png" =>
                    header.AsSpan(0, 8).SequenceEqual(
                        new byte[]
                        {
                        0x89, 0x50, 0x4E, 0x47,
                        0x0D, 0x0A, 0x1A, 0x0A
                        }),

                ".webp" =>
                    header.AsSpan(0, 4).SequenceEqual("RIFF"u8) &&
                    header.AsSpan(8, 4).SequenceEqual("WEBP"u8),

                _ => false
            };
        }
    }
}
