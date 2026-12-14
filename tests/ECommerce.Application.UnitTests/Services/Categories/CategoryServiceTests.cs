using Application.Exceptions;
using AutoMapper;
using ECommerce.Application.DTOs.Categories;
using ECommerce.Application.Interfaces.Images;
using ECommerce.Application.Services.Categories;
using ECommerce.Domain.Entities.CatalogEntities;
using ECommerce.Domain.Interfaces;
using ECommerce.Domain.Interfaces.CatalogInterfaces;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace ECommerce.Application.UnitTests.Services.Categories;

public class CategoryServiceTests
{
    private const string OldId = "old-image";
    private const string NewId = "new-image";
    private const string OldUrl = "https://example.invalid/old.png";
    private const string NewUrl = "https://example.invalid/new.png";

    private readonly Mock<ICategoryRepository> _repo = new(MockBehavior.Strict);
    private readonly Mock<IUnitOfWork> _uow = new(MockBehavior.Strict);
    private readonly Mock<IImageService> _images = new(MockBehavior.Strict);
    private readonly Mock<IMapper> _mapper = new(MockBehavior.Strict);
    private readonly Mock<IValidator<CreateCategoryDto>> _createValidator = new(MockBehavior.Strict);
    private readonly Mock<IValidator<UpdateCategoryDto>> _updateValidator = new(MockBehavior.Strict);
    private readonly List<string> _events = new();
    private readonly CategoryService _service;

    public CategoryServiceTests()
    {
        // Validation and mapping are independent concerns. These tests exercise service orchestration.
        _createValidator.Setup(v => v.ValidateAsync(It.IsAny<CreateCategoryDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());
        _updateValidator.Setup(v => v.ValidateAsync(It.IsAny<UpdateCategoryDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        _repo.Setup(r => r.ExistsByNameAsync(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _repo.Setup(r => r.AddAsync(It.IsAny<Category>(), It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("add")).Returns(Task.CompletedTask);
        _repo.Setup(r => r.Delete(It.IsAny<Category>()))
            .Callback(() => _events.Add("mark-delete"));

        _mapper.Setup(m => m.Map<Category>(It.IsAny<object>()))
            .Returns((object source) =>
            {
                var dto = (CreateCategoryDto)source;
                return new Category { Id = Guid.NewGuid(), Name = dto.Name, Description = dto.Description, ParentCategoryId = dto.ParentCategoryId };
            });
        _mapper.Setup(m => m.Map(It.IsAny<UpdateCategoryDto>(), It.IsAny<Category>()))
            .Returns((UpdateCategoryDto dto, Category entity) =>
            {
                entity.Name = dto.Name;
                entity.Description = dto.Description;
                entity.ParentCategoryId = dto.ParentCategoryId;
                return entity;
            });
        _mapper.Setup(m => m.Map<CategoryDto>(It.IsAny<object>()))
            .Returns((object source) =>
            {
                var entity = (Category)source;
                return new CategoryDto { Id = entity.Id, Name = entity.Name, Description = entity.Description, ParentCategoryId = entity.ParentCategoryId, ImageUrl = entity.ImageUrl };
            });

        _images.Setup(s => s.UploadImageAsync(It.IsAny<Stream>(), It.IsAny<string>(), "ecommerce/categories", It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("upload"))
            .ReturnsAsync(new ImageUploadResult(NewUrl, NewId));
        _images.Setup(s => s.DeleteImageAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((string id, CancellationToken _) => _events.Add($"delete:{id}"))
            .Returns(Task.CompletedTask);

        _uow.Setup(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("begin")).Returns(Task.CompletedTask);
        _uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("save")).ReturnsAsync(1);
        _uow.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("commit")).Returns(Task.CompletedTask);
        _uow.Setup(u => u.RollbackAsync(CancellationToken.None))
            .Callback(() => _events.Add("rollback")).Returns(Task.CompletedTask);

        _service = new CategoryService(_repo.Object, _uow.Object, _mapper.Object,
            _images.Object, _createValidator.Object, _updateValidator.Object,
            NullLogger<CategoryService>.Instance);
    }

    private static CreateCategoryDto CreateDto() => new() { Name = "Electronics" };
    private static UpdateCategoryDto UpdateDto() => new() { Name = "Electronics", Description = "Updated" };
    // The image bytes are deliberately not tested here; the storage adapter is mocked.
    private static ImageUploadFile Image(Stream stream) => new(stream, "category.png");

    private Category ExistingCategory()
    {
        var category = new Category { Id = Guid.NewGuid(), Name = "Electronics", ImageUrl = OldUrl, ImagePublicId = OldId };
        _repo.Setup(r => r.GetByIdAsync(category.Id, It.IsAny<CancellationToken>())).ReturnsAsync(category);
        return category;
    }

    private void FailSave(Exception error)
    {
        _uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("save-failed")).ThrowsAsync(error);
    }

    private void VerifyNoImageDeletion() => _images.Verify(s => s.DeleteImageAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    private void VerifyNoCommit() => _uow.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);

    [Fact]
    public async Task Create_WhenUploadFails_ShouldNotStartTransactionOrSave()
    {
        using var stream = new MemoryStream();
        var error = new InvalidOperationException("Upload failed");
        _images.Setup(s => s.UploadImageAsync(stream, "category.png", "ecommerce/categories", It.IsAny<CancellationToken>())).ThrowsAsync(error);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateCategoryAsync(CreateDto(), Image(stream)));

        actual.Should().BeSameAs(error);
        _uow.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _repo.Verify(r => r.AddAsync(It.IsAny<Category>(), It.IsAny<CancellationToken>()), Times.Never);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoCommit();
        VerifyNoImageDeletion();
    }

    [Fact]
    public async Task Create_WhenBeginFails_ShouldCleanUpNewImageWithoutRollback()
    {
        using var stream = new MemoryStream();
        var error = new InvalidOperationException("Begin failed");
        _uow.Setup(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>())).ThrowsAsync(error);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateCategoryAsync(CreateDto(), Image(stream)));

        actual.Should().BeSameAs(error);
        _images.Verify(s => s.DeleteImageAsync(NewId, CancellationToken.None), Times.Once);
        _uow.Verify(u => u.RollbackAsync(It.IsAny<CancellationToken>()), Times.Never);
        _repo.Verify(r => r.AddAsync(It.IsAny<Category>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoCommit();
    }

    [Fact]
    public async Task Create_WhenSaveFails_ShouldRollbackBeforeCleaningNewImage()
    {
        using var stream = new MemoryStream();
        using var cts = new CancellationTokenSource();
        var error = new InvalidOperationException("Save failed");
        FailSave(error);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateCategoryAsync(CreateDto(), Image(stream), cts.Token));

        actual.Should().BeSameAs(error);
        _events.Should().Equal("upload", "begin", "add", "save-failed", "rollback", $"delete:{NewId}");
        _uow.Verify(u => u.SaveChangesAsync(cts.Token), Times.Once);
        _uow.Verify(u => u.RollbackAsync(CancellationToken.None), Times.Once);
        _images.Verify(s => s.DeleteImageAsync(NewId, CancellationToken.None), Times.Once);
        VerifyNoCommit();
    }

    [Fact]
    public async Task Create_WhenRollbackFails_ShouldPreserveImageAndOriginalError()
    {
        using var stream = new MemoryStream();
        var error = new InvalidOperationException("Save failed");
        FailSave(error);
        _uow.Setup(u => u.RollbackAsync(CancellationToken.None)).ThrowsAsync(new InvalidOperationException("Rollback failed"));

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateCategoryAsync(CreateDto(), Image(stream)));

        actual.Should().BeSameAs(error);
        _uow.Verify(u => u.RollbackAsync(CancellationToken.None), Times.Once);
        VerifyNoImageDeletion();
        VerifyNoCommit();
    }

    [Fact]
    public async Task Create_WhenCommitOutcomeIsUncertain_ShouldPreserveImage()
    {
        using var stream = new MemoryStream();
        var error = new InvalidOperationException("Commit outcome unknown");
        _uow.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ThrowsAsync(error);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateCategoryAsync(CreateDto(), Image(stream)));

        actual.Should().BeSameAs(error);
        _uow.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
        VerifyNoImageDeletion();
    }

    [Fact]
    public async Task Create_WhenCleanupAlsoFails_ShouldRethrowOriginalSaveError()
    {
        using var stream = new MemoryStream();
        var error = new InvalidOperationException("Save failed");
        FailSave(error);
        _images.Setup(s => s.DeleteImageAsync(NewId, CancellationToken.None)).ThrowsAsync(new InvalidOperationException("Cleanup failed"));

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateCategoryAsync(CreateDto(), Image(stream)));

        actual.Should().BeSameAs(error);
        _images.Verify(s => s.DeleteImageAsync(NewId, CancellationToken.None), Times.Once);
        _uow.Verify(u => u.RollbackAsync(CancellationToken.None), Times.Once);
        VerifyNoCommit();
    }

    [Fact]
    public async Task Update_WhenNoReplacementAndSaveFails_ShouldNotDeleteExistingImage()
    {
        var category = ExistingCategory();
        FailSave(new InvalidOperationException("Save failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateCategoryAsync(category.Id, UpdateDto()));

        category.ImagePublicId.Should().Be(OldId);
        _images.Verify(s => s.UploadImageAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoImageDeletion();
        VerifyNoCommit();
    }

    [Fact]
    public async Task Update_WhenReplacementSucceeds_ShouldCommitBeforeDeletingOldImage()
    {
        var category = ExistingCategory();
        using var stream = new MemoryStream();

        var result = await _service.UpdateCategoryAsync(category.Id, UpdateDto(), Image(stream));

        result.ImageUrl.Should().Be(NewUrl);
        category.ImagePublicId.Should().Be(NewId);
        _events.Should().Equal("upload", "begin", "save", "commit", $"delete:{OldId}");
        _images.Verify(s => s.DeleteImageAsync(OldId, CancellationToken.None), Times.Once);
        _images.Verify(s => s.DeleteImageAsync(NewId, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_WhenReplacementSaveFails_ShouldDeleteOnlyNewImage()
    {
        var category = ExistingCategory();
        using var stream = new MemoryStream();
        FailSave(new InvalidOperationException("Save failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateCategoryAsync(category.Id, UpdateDto(), Image(stream)));

        _events.Should().Equal("upload", "begin", "save-failed", "rollback", $"delete:{NewId}");
        _images.Verify(s => s.DeleteImageAsync(OldId, It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoCommit();
    }

    [Fact]
    public async Task Update_WhenOldImageCleanupFails_ShouldStillReturnSuccessfulUpdate()
    {
        var category = ExistingCategory();
        using var stream = new MemoryStream();
        _images.Setup(s => s.DeleteImageAsync(OldId, CancellationToken.None)).ThrowsAsync(new InvalidOperationException("Cleanup failed"));

        var result = await _service.UpdateCategoryAsync(category.Id, UpdateDto(), Image(stream));

        result.ImageUrl.Should().Be(NewUrl);
        _uow.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
        _images.Verify(s => s.DeleteImageAsync(OldId, CancellationToken.None), Times.Once);
        _images.Verify(s => s.DeleteImageAsync(NewId, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Delete_WhenCategoryHasProducts_ShouldRejectWithoutDeletingAnything()
    {
        var category = ExistingCategory();
        _repo.Setup(r => r.HasSubCategoriesAsync(category.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _repo.Setup(r => r.HasProductsAsync(category.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() => _service.DeleteCategoryAsync(category.Id));

        _repo.Verify(r => r.HasProductsAsync(category.Id, It.IsAny<CancellationToken>()), Times.Once);
        _repo.Verify(r => r.Delete(It.IsAny<Category>()), Times.Never);
        _uow.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoImageDeletion();
    }

    [Fact]
    public async Task Delete_WhenSaveFails_ShouldNotDeleteOldImage()
    {
        var category = ExistingCategory();
        _repo.Setup(r => r.HasSubCategoriesAsync(category.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _repo.Setup(r => r.HasProductsAsync(category.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        FailSave(new InvalidOperationException("Save failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DeleteCategoryAsync(category.Id));

        _repo.Verify(r => r.Delete(category), Times.Once);
        _uow.Verify(u => u.RollbackAsync(CancellationToken.None), Times.Once);
        VerifyNoCommit();
        VerifyNoImageDeletion();
    }

    [Fact]
    public async Task DeleteImage_WhenSuccessful_ShouldClearReferencesAndCommitBeforeCloudinaryDelete()
    {
        var category = ExistingCategory();

        await _service.DeleteCategoryImageAsync(category.Id);

        category.ImageUrl.Should().BeNull();
        category.ImagePublicId.Should().BeNull();
        _repo.Verify(r => r.Delete(It.IsAny<Category>()), Times.Never);
        _events.Should().Equal("begin", "save", "commit", $"delete:{OldId}");
    }
}
