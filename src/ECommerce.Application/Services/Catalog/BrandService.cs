using Application.Exceptions;
using AutoMapper;
using ECommerce.Application.DTOs.Brands;
using ECommerce.Application.Interfaces.Catalog;
using ECommerce.Application.Interfaces.Images;
using ECommerce.Domain.Entities.CatalogEntities;
using ECommerce.Domain.Interfaces;
using ECommerce.Domain.Interfaces.CatalogInterfaces;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace ECommerce.Application.Services.Catalog
{
    public class BrandService : IBrandService
    {
        private readonly IBrandRepository _brandRepo;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;
        private readonly IImageService _imageService;
        private readonly IValidator<CreateBrandDto> _createValidator;
        private readonly IValidator<UpdateBrandDto> _updateValidator;
        private readonly ILogger<BrandService> _logger;

        private const string ImageFolder = "ecommerce/brands";

        public BrandService(
            IBrandRepository brandRepo,
            IUnitOfWork unitOfWork,
            IMapper mapper,
            IImageService imageService,
            IValidator<CreateBrandDto> createValidator,
            IValidator<UpdateBrandDto> updateValidator,
            ILogger<BrandService> logger)
        {
            _brandRepo = brandRepo;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
            _imageService = imageService;
            _createValidator = createValidator;
            _updateValidator = updateValidator;
            _logger = logger;
        }

        public async Task<IReadOnlyList<BrandDto>> GetAllBrandsAsync(
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            var brands = includeInactive
                ? await _brandRepo.GetAllAsync(cancellationToken)
                : await _brandRepo.FindAsync(
                    b => b.IsActive,
                    cancellationToken);

            return _mapper.Map<IReadOnlyList<BrandDto>>(brands);
        }

        public async Task<BrandDto> GetBrandByIdAsync(
            Guid brandId,
            bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            var brand = await GetExistingBrandAsync(
                brandId, cancellationToken);

            if (!includeInactive && !brand.IsActive)
            {
                throw new NotFoundException("Brand not found.");
            }

            return _mapper.Map<BrandDto>(brand);
        }

        public async Task<BrandDto> CreateBrandAsync(
            CreateBrandDto dto,
            ImageUploadFile? logo = null,
            CancellationToken cancellationToken = default)
        {
            // 1. Validate DTO
            var validationResult = await _createValidator.ValidateAsync(
                dto, cancellationToken);

            if (!validationResult.IsValid)
            {
                throw new BadRequestException(
                    string.Join("; ", validationResult.Errors
                        .Select(e => e.ErrorMessage)));
            }

            // 2. Normalize name
            var name = dto.Name.Trim();

            // 3. Check duplicate name
            var nameExists = await _brandRepo.ExistsByNameAsync(
                name,
                cancellationToken: cancellationToken);

            if (nameExists)
            {
                throw new ConflictException(
                    "A brand with this name already exists.");
            }

            // 4. Map DTO to entity
            var brand = _mapper.Map<Brand>(dto);

            brand.Name = name;
            brand.Description = dto.Description?.Trim();

            // 5. Upload optional logo
            if (logo is not null)
            {
                var uploadResult = await _imageService.UploadImageAsync(
                    logo.Content,
                    logo.FileName,
                    ImageFolder,
                    cancellationToken);

                brand.LogoUrl = uploadResult.Url;
                brand.LogoPublicId = uploadResult.PublicId;
            }

            // 6. Persist brand
            await PersistBrandAsync(
                brand,
                brand.LogoPublicId,
                isNew: true,
                cancellationToken: cancellationToken);

            // 7. Return response
            return _mapper.Map<BrandDto>(brand);
        }

        public async Task<BrandDto> UpdateBrandAsync(
            Guid brandId,
            UpdateBrandDto dto,
            ImageUploadFile? logo = null,
            CancellationToken cancellationToken = default)
        {
            // 1. Validate DTO
            var validationResult = await _updateValidator.ValidateAsync(
                dto, cancellationToken);

            if (!validationResult.IsValid)
            {
                throw new BadRequestException(
                    string.Join("; ", validationResult.Errors
                        .Select(e => e.ErrorMessage)));
            }

            // 2. Retrieve existing brand
            var brand = await GetExistingBrandAsync(
                brandId, cancellationToken);

            // 3. Normalize name
            var name = dto.Name.Trim();

            // 4. Check duplicate name
            var nameExists = await _brandRepo.ExistsByNameAsync(
                name,
                excludeBrandId: brandId,
                cancellationToken: cancellationToken);

            if (nameExists)
            {
                throw new ConflictException(
                    "A brand with this name already exists.");
            }

            // 5. Preserve old logo identifier
            var oldLogoPublicId = brand.LogoPublicId;

            // 6. Update tracked entity
            _mapper.Map(dto, brand);

            brand.Name = name;
            brand.Description = dto.Description?.Trim();

            // 7. Upload optional replacement logo
            ImageUploadResult? newLogo = null;

            if (logo is not null)
            {
                newLogo = await _imageService.UploadImageAsync(
                    logo.Content,
                    logo.FileName,
                    ImageFolder,
                    cancellationToken);

                brand.LogoUrl = newLogo.Url;
                brand.LogoPublicId = newLogo.PublicId;
            }

            // 8. Persist changes
            await PersistBrandAsync(
                brand,
                newLogo?.PublicId,
                isNew: false,
                cancellationToken: cancellationToken);

            // 9. Delete old logo after successful commit
            if (newLogo is not null &&
                oldLogoPublicId != newLogo.PublicId)
            {
                await TryDeleteLogoAsync(oldLogoPublicId);
            }

            // 10. Return response
            return _mapper.Map<BrandDto>(brand);
        }

        public async Task DeleteBrandAsync(
            Guid brandId,
            CancellationToken cancellationToken = default)
        {
            // 1. Retrieve existing brand
            var brand = await GetExistingBrandAsync(
                brandId, cancellationToken);

            // 2. Check for associated products
            var hasProducts = await _brandRepo.HasProductsAsync(
                brandId, cancellationToken);

            if (hasProducts)
            {
                throw new ConflictException(
                    "Cannot delete a brand that has products.");
            }

            // 3. Preserve old logo identifier
            var oldLogoPublicId = brand.LogoPublicId;

            // 4. Clear logo references
            brand.LogoUrl = null;
            brand.LogoPublicId = null;

            // 5. Mark brand for soft deletion
            _brandRepo.Delete(brand);

            // 6. Persist changes
            await PersistBrandAsync(
                brand,
                newLogoPublicId: null,
                isNew: false,
                cancellationToken: cancellationToken);

            // 7. Delete logo after successful commit
            await TryDeleteLogoAsync(oldLogoPublicId);
        }

        public async Task DeleteBrandLogoAsync(
            Guid brandId,
            CancellationToken cancellationToken = default)
        {
            // 1. Retrieve existing brand
            var brand = await GetExistingBrandAsync(
                brandId, cancellationToken);

            // 2. Return if no logo exists
            if (string.IsNullOrWhiteSpace(brand.LogoPublicId) &&
                string.IsNullOrWhiteSpace(brand.LogoUrl))
            {
                return;
            }

            // 3. Preserve old logo identifier
            var oldLogoPublicId = brand.LogoPublicId;

            // 4. Clear logo references
            brand.LogoUrl = null;
            brand.LogoPublicId = null;

            // 5. Persist changes
            await PersistBrandAsync(
                brand,
                newLogoPublicId: null,
                isNew: false,
                cancellationToken: cancellationToken);

            // 6. Delete logo after successful commit
            await TryDeleteLogoAsync(oldLogoPublicId);
        }

        private async Task<Brand> GetExistingBrandAsync(
            Guid brandId,
            CancellationToken cancellationToken)
        {
            var brand = await _brandRepo.GetByIdAsync(
                brandId, cancellationToken);

            if (brand is null || brand.IsDeleted)
            {
                throw new NotFoundException("Brand not found.");
            }

            return brand;
        }

        private async Task TryDeleteLogoAsync(string? publicId)
        {
            if (string.IsNullOrWhiteSpace(publicId))
                return;

            try
            {
                await _imageService.DeleteImageAsync(
                    publicId,
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to clean up Cloudinary logo {PublicId}.",
                    publicId);
            }
        }

        private async Task PersistBrandAsync(
            Brand brand,
            string? newLogoPublicId,
            bool isNew,
            CancellationToken cancellationToken)
        {
            var transactionStarted = false;
            var commitAttempted = false;

            try
            {
                await _unitOfWork.BeginTransactionAsync(
                    cancellationToken);

                transactionStarted = true;

                if (isNew)
                {
                    await _brandRepo.AddAsync(
                        brand, cancellationToken);
                }

                await _unitOfWork.SaveChangesAsync(
                    cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                commitAttempted = true;

                await _unitOfWork.CommitAsync(
                    cancellationToken);
            }
            catch
            {
                if (!commitAttempted)
                {
                    var safeToCleanup = !transactionStarted;

                    if (transactionStarted)
                    {
                        try
                        {
                            await _unitOfWork.RollbackAsync(
                                CancellationToken.None);

                            safeToCleanup = true;
                        }
                        catch (Exception rollbackException)
                        {
                            _logger.LogError(
                                rollbackException,
                                "Failed to roll back brand persistence.");
                        }
                    }

                    if (safeToCleanup)
                    {
                        await TryDeleteLogoAsync(newLogoPublicId);
                    }
                    else
                    {
                        _logger.LogWarning(
                            "Logo cleanup deferred for PublicId {PublicId}. " +
                            "Database rollback could not be confirmed.",
                            newLogoPublicId);
                    }
                }
                else
                {
                    _logger.LogWarning(
                        "Brand commit outcome is uncertain. " +
                        "BrandId: {BrandId}, PublicId: {PublicId}",
                        brand.Id,
                        newLogoPublicId);
                }

                throw;
            }
        }
    }
}
