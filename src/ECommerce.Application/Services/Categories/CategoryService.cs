using Application.Exceptions;
using AutoMapper;
using ECommerce.Application.DTOs.Categories;
using ECommerce.Application.Interfaces.Categories;
using ECommerce.Application.Interfaces.Images;
using ECommerce.Domain.Entities.CatalogEntities;
using ECommerce.Domain.Interfaces;
using ECommerce.Domain.Interfaces.CatalogInterfaces;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace ECommerce.Application.Services.Categories
{
    public class CategoryService : ICategoryService
    {
        private readonly ICategoryRepository _categoryRepo;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IMapper _mapper;
        private readonly IImageService _imageService;
        private readonly IValidator<CreateCategoryDto> _createValidator;
        private readonly IValidator<UpdateCategoryDto> _updateValidator;
        private readonly ILogger<CategoryService> _logger;
        private const string ImageFolder = "ecommerce/categories";

        public CategoryService(
            ICategoryRepository categoryRepo,
            IUnitOfWork unitOfWork,
            IMapper mapper,
            IImageService imageService,
            IValidator<CreateCategoryDto> createValidator,
            IValidator<UpdateCategoryDto> updateValidator,
            ILogger<CategoryService> logger)
        {
            _categoryRepo = categoryRepo;
            _unitOfWork = unitOfWork;
            _mapper = mapper;
            _imageService = imageService;
            _createValidator = createValidator;
            _updateValidator = updateValidator;
            _logger = logger;
        }

        public async Task<IReadOnlyList<CategoryDto>> GetAllCategoriesAsync(
            CancellationToken cancellationToken = default)
        {
            var categories = await _categoryRepo.GetAllAsync(
                cancellationToken);

            return _mapper.Map<IReadOnlyList<CategoryDto>>(categories);
        }

        public async Task<CategoryDto> GetCategoryByIdAsync(
            Guid categoryId,
            CancellationToken cancellationToken = default)
        {
            var category = await GetExistingCategoryAsync(
                categoryId, cancellationToken);

            return _mapper.Map<CategoryDto>(category);
        }

        public async Task<CategoryDto> CreateCategoryAsync(
            CreateCategoryDto dto,
            ImageUploadFile? image = null,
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

            // 3. Validate parent category
            if (dto.ParentCategoryId.HasValue)
            {
                await GetExistingCategoryAsync(
                    dto.ParentCategoryId.Value,
                    cancellationToken);
            }

            // 4. Check duplicate category name
            var nameExists = await _categoryRepo.ExistsByNameAsync(
                name,
                dto.ParentCategoryId,
                cancellationToken: cancellationToken);

            if (nameExists)
            {
                throw new ConflictException(
                    "A category with this name already exists under the same parent.");
            }

            // 5. Map DTO to entity
            var category = _mapper.Map<Category>(dto);
            category.Name = name;

            // 6. Upload optional image
            if (image is not null)
            {
                var uploadResult = await _imageService.UploadImageAsync(
                    image.Content,
                    image.FileName,
                    ImageFolder,
                    cancellationToken);

                category.ImageUrl = uploadResult.Url;
                category.ImagePublicId = uploadResult.PublicId;
            }

            // 7. Persist category
            await PersistCategoryAsync(
                category,
                category.ImagePublicId,
                isNew: true,
                cancellationToken: cancellationToken);

            // 8. Return created category
            return _mapper.Map<CategoryDto>(category);
        }

        public async Task<CategoryDto> UpdateCategoryAsync(
                    Guid categoryId,
                    UpdateCategoryDto dto,
                    ImageUploadFile? image = null,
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

            // 2. Retrieve existing category
            var category = await GetExistingCategoryAsync(
                categoryId, cancellationToken);

            // 3. Normalize name
            var name = dto.Name.Trim();

            // 4. Validate parent hierarchy
            await ValidateParentCategoryAsync(
                categoryId,
                dto.ParentCategoryId,
                cancellationToken);

            // 5. Check duplicate name
            var nameExists = await _categoryRepo.ExistsByNameAsync(
                name,
                dto.ParentCategoryId,
                excludeCategoryId: categoryId,
                cancellationToken: cancellationToken);

            if (nameExists)
            {
                throw new ConflictException(
                    "A category with this name already exists under the same parent.");
            }

            // 6. Preserve old image identifier
            var oldImagePublicId = category.ImagePublicId;

            // 7. Update tracked entity
            _mapper.Map(dto, category);
            category.Name = name;

            // 8. Upload optional replacement image
            ImageUploadResult? newImage = null;

            if (image is not null)
            {
                newImage = await _imageService.UploadImageAsync(
                    image.Content,
                    image.FileName,
                    ImageFolder,
                    cancellationToken);

                category.ImageUrl = newImage.Url;
                category.ImagePublicId = newImage.PublicId;
            }

            // 9. Persist changes
            await PersistCategoryAsync(
                category,
                newImage?.PublicId,
                isNew: false,
                cancellationToken: cancellationToken);

            // 10. Delete old image after successful commit
            if (newImage is not null &&
                oldImagePublicId != newImage.PublicId)
            {
                await TryDeleteImageAsync(oldImagePublicId);
            }

            // 11. Return updated category
            return _mapper.Map<CategoryDto>(category);
        }

        public async Task DeleteCategoryAsync(
                    Guid categoryId,
                    CancellationToken cancellationToken = default)
        {
            // 1. Retrieve existing category
            var category = await GetExistingCategoryAsync(
                categoryId,
                cancellationToken);

            // 2. Check for subcategories
            var hasSubCategories = await _categoryRepo
                .HasSubCategoriesAsync(
                    categoryId,
                    cancellationToken);

            if (hasSubCategories)
            {
                throw new ConflictException(
                    "Cannot delete a category that has subcategories.");
            }

            // 3. Check for products
            var hasProducts = await _categoryRepo
                .HasProductsAsync(
                    categoryId,
                    cancellationToken);

            if (hasProducts)
            {
                throw new ConflictException(
                    "Cannot delete a category that has products.");
            }

            // 4. Preserve image identifier
            var oldImagePublicId = category.ImagePublicId;

            // 5. Clear image references
            category.ImageUrl = null;
            category.ImagePublicId = null;

            // 6. Mark category for soft deletion
            _categoryRepo.Delete(category);

            // 7. Persist changes
            await PersistCategoryAsync(
                category,
                newImagePublicId: null,
                isNew: false,
                cancellationToken: cancellationToken);

            // 8. Delete image after successful commit
            await TryDeleteImageAsync(oldImagePublicId);
        }

        public async Task DeleteCategoryImageAsync(
                Guid categoryId,
                CancellationToken cancellationToken = default)
        {
            // 1. Retrieve existing category
            var category = await GetExistingCategoryAsync(
                categoryId,
                cancellationToken);

            // 2. Return if there is no image
            if (string.IsNullOrWhiteSpace(category.ImagePublicId) &&
                string.IsNullOrWhiteSpace(category.ImageUrl))
            {
                return;
            }

            // 3. Preserve image identifier
            var oldImagePublicId = category.ImagePublicId;

            // 4. Clear image references
            category.ImageUrl = null;
            category.ImagePublicId = null;

            // 5. Persist changes
            await PersistCategoryAsync(
                category,
                newImagePublicId: null,
                isNew: false,
                cancellationToken: cancellationToken);

            // 6. Delete image after successful commit
            await TryDeleteImageAsync(oldImagePublicId);
        }

        private async Task<Category> GetExistingCategoryAsync(
            Guid categoryId,
            CancellationToken cancellationToken)
        {
            var category = await _categoryRepo.GetByIdAsync(
                categoryId, cancellationToken);

            if (category is null || category.IsDeleted)
            {
                throw new NotFoundException("Category not found.");
            }

            return category;
        }

        private async Task TryDeleteImageAsync(string? publicId)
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
                    "Failed to clean up Cloudinary image {PublicId}.",
                    publicId);
            }
        }

        private async Task ValidateParentCategoryAsync(
                Guid categoryId,
                Guid? parentCategoryId,
                CancellationToken cancellationToken)
        {
            var currentParentId = parentCategoryId;
            var visited = new HashSet<Guid>();

            while (currentParentId.HasValue)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (currentParentId.Value == categoryId)
                {
                    throw new BadRequestException(
                        "A category cannot be its own ancestor.");
                }

                if (!visited.Add(currentParentId.Value))
                {
                    throw new ConflictException(
                        "A circular category hierarchy already exists.");
                }

                var parent = await GetExistingCategoryAsync(
                    currentParentId.Value,
                    cancellationToken);

                currentParentId = parent.ParentCategoryId;
            }
        }

        private async Task PersistCategoryAsync(
                Category category,
                string? newImagePublicId,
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
                    await _categoryRepo.AddAsync(
                        category, cancellationToken);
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
                                "Failed to roll back category persistence.");
                        }
                    }

                    if (safeToCleanup)
                    {
                        await TryDeleteImageAsync(newImagePublicId);
                    }
                    else
                    {
                        _logger.LogWarning(
                            "Image cleanup deferred for PublicId {PublicId}. " +
                            "Database rollback could not be confirmed.",
                            newImagePublicId);
                    }
                }
                else
                {
                    _logger.LogWarning(
                        "Category commit outcome is uncertain. " +
                        "CategoryId: {CategoryId}, PublicId: {PublicId}",
                        category.Id,
                        newImagePublicId);
                }

                throw;
            }
        }
    }
}
