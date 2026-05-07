using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace EventEase.Services
{
    public class BlobStorageService
    {
        private readonly BlobContainerClient _containerClient;
        private readonly string[] _allowedContentTypes =
        {
            "image/jpeg",
            "image/png",
            "image/gif",
            "image/webp"
        };

        public BlobStorageService(IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("AzureBlobStorage") ?? "UseDevelopmentStorage=true";
            var containerName = configuration["AzureBlobStorage:ContainerName"] ?? "venue-images";

            _containerClient = new BlobContainerClient(connectionString, containerName);
        }

        public async Task<string?> UploadImageAsync(IFormFile? imageFile)
        {
            if (imageFile == null || imageFile.Length == 0)
            {
                return null;
            }

            if (!_allowedContentTypes.Contains(imageFile.ContentType.ToLowerInvariant()))
            {
                throw new InvalidOperationException("Only JPG, PNG, GIF or WEBP image files are allowed.");
            }

            var extension = Path.GetExtension(imageFile.FileName).ToLowerInvariant();
            var blobName = $"{Guid.NewGuid()}{extension}";

            await _containerClient.CreateIfNotExistsAsync(PublicAccessType.Blob);

            var blobClient = _containerClient.GetBlobClient(blobName);

            var uploadOptions = new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders
                {
                    ContentType = imageFile.ContentType
                }
            };

            await using var stream = imageFile.OpenReadStream();
            await blobClient.UploadAsync(stream, uploadOptions);

            return blobClient.Uri.ToString();
        }
    }
}
