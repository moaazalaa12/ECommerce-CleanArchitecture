using Application.Exceptions;
using AutoMapper;
using ECommerce.Application.DTOs.Brands;
using ECommerce.Application.Interfaces.Images;
using ECommerce.Application.Services.Catalog;
using ECommerce.Domain.Entities.CatalogEntities;
using ECommerce.Domain.Interfaces;
using ECommerce.Domain.Interfaces.CatalogInterfaces;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ECommerce.Application.UnitTests.Services.Brands;

public class BrandServiceTests
{
    private const string OldId = "old-image";
    private const string NewId = "new-image";
    private const string OldUrl = "https://example.invalid/old.png";
    private const string NewUrl = "https://example.invalid/new.png";

    private readonly Mock<IBrandRepository> _repo = new(MockBehavior.Strict);
    private readonly Mock<IUnitOfWork> _uow = new(MockBehavior.Strict);
    private readonly Mock<IImageService> _images = new(MockBehavior.Strict);
    private readonly Mock<IMapper> _mapper = new(MockBehavior.Strict);
    private readonly Mock<IValidator<CreateBrandDto>> _createValidator = new(MockBehavior.Strict);
    private readonly Mock<IValidator<UpdateBrandDto>> _updateValidator = new(MockBehavior.Strict);
    private readonly List<string> _events = new();
    private readonly BrandService _service;

    public BrandServiceTests()
    {
        // Validation and mapping are independent concerns. These tests exercise service orchestration.
        _createValidator.Setup(v => v.ValidateAsync(It.IsAny<CreateBrandDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());
        _updateValidator.Setup(v => v.ValidateAsync(It.IsAny<UpdateBrandDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        _repo.Setup(r => r.ExistsByNameAsync(It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _repo.Setup(r => r.AddAsync(It.IsAny<Brand>(), It.IsAny<CancellationToken>()))
            .Callback(() => _events.Add("add")).Returns(Task.CompletedTask);
        _repo.Setup(r => r.Delete(It.IsAny<Brand>()))
            .Callback(() => _events.Add("mark-delete"));

        _mapper.Setup(m => m.Map<Brand>(It.IsAny<object>()))
            .Returns((object source) =>
            {
                var dto = (CreateBrandDto)source;
                return new Brand { Id = Guid.NewGuid(), Name = dto.Name, Description = dto.Description, IsActive = dto.IsActive };
            });
        _mapper.Setup(m => m.Map(It.IsAny<UpdateBrandDto>(), It.IsAny<Brand>()))
            .Returns((UpdateBrandDto dto, Brand entity) =>
            {
                entity.Name = dto.Name;
                entity.Description = dto.Description;
                if (dto.IsActive.HasValue)
                    entity.IsActive = dto.IsActive.Value;
                return entity;
            });
        _mapper.Setup(m => m.Map<BrandDto>(It.IsAny<object>()))
            .Returns((object source) =>
            {
                var entity = (Brand)source;
                return new BrandDto { Id = entity.Id, Name = entity.Name, Description = entity.Description, IsActive = entity.IsActive, LogoUrl = entity.LogoUrl };
            });

        _images.Setup(s => s.UploadImageAsync(It.IsAny<Stream>(), It.IsAny<string>(), "ecommerce/brands", It.IsAny<CancellationToken>()))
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

        _service = new BrandService(_repo.Object, _uow.Object, _mapper.Object,
            _images.Object, _createValidator.Object, _updateValidator.Object,
            NullLogger<BrandService>.Instance);
    }

    private static CreateBrandDto CreateDto() => new() { Name = "Samsung" };
    private static UpdateBrandDto UpdateDto() => new() { Name = "Samsung", Description = "Updated" };
    // The image bytes are deliberately not tested here; the storage adapter is mocked.
    private static ImageUploadFile Image(Stream stream) => new(stream, "brand.png");

    private Brand ExistingBrand()
    {
        var brand = new Brand { Id = Guid.NewGuid(), Name = "Samsung", LogoUrl = OldUrl, LogoPublicId = OldId };
        _repo.Setup(r => r.GetByIdAsync(brand.Id, It.IsAny<CancellationToken>())).ReturnsAsync(brand);
        return brand;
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
        _images.Setup(s => s.UploadImageAsync(stream, "brand.png", "ecommerce/brands", It.IsAny<CancellationToken>())).ThrowsAsync(error);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateBrandAsync(CreateDto(), Image(stream)));

        actual.Should().BeSameAs(error);
        _uow.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _repo.Verify(r => r.AddAsync(It.IsAny<Brand>(), It.IsAny<CancellationToken>()), Times.Never);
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

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateBrandAsync(CreateDto(), Image(stream)));

        actual.Should().BeSameAs(error);
        _images.Verify(s => s.DeleteImageAsync(NewId, CancellationToken.None), Times.Once);
        _uow.Verify(u => u.RollbackAsync(It.IsAny<CancellationToken>()), Times.Never);
        _repo.Verify(r => r.AddAsync(It.IsAny<Brand>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoCommit();
    }

    [Fact]
    public async Task Create_WhenSaveFails_ShouldRollbackBeforeCleaningNewImage()
    {
        using var stream = new MemoryStream();
        using var cts = new CancellationTokenSource();
        var error = new InvalidOperationException("Save failed");
        FailSave(error);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateBrandAsync(CreateDto(), Image(stream), cts.Token));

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

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateBrandAsync(CreateDto(), Image(stream)));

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

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateBrandAsync(CreateDto(), Image(stream)));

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

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateBrandAsync(CreateDto(), Image(stream)));

        actual.Should().BeSameAs(error);
        _images.Verify(s => s.DeleteImageAsync(NewId, CancellationToken.None), Times.Once);
        _uow.Verify(u => u.RollbackAsync(CancellationToken.None), Times.Once);
        VerifyNoCommit();
    }

    [Fact]
    public async Task Update_WhenNoReplacementAndSaveFails_ShouldNotDeleteExistingImage()
    {
        var brand = ExistingBrand();
        FailSave(new InvalidOperationException("Save failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateBrandAsync(brand.Id, UpdateDto()));

        brand.LogoPublicId.Should().Be(OldId);
        _images.Verify(s => s.UploadImageAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoImageDeletion();
        VerifyNoCommit();
    }

    [Fact]
    public async Task Update_WhenReplacementSucceeds_ShouldCommitBeforeDeletingOldImage()
    {
        var brand = ExistingBrand();
        using var stream = new MemoryStream();

        var result = await _service.UpdateBrandAsync(brand.Id, UpdateDto(), Image(stream));

        result.LogoUrl.Should().Be(NewUrl);
        brand.LogoPublicId.Should().Be(NewId);
        _events.Should().Equal("upload", "begin", "save", "commit", $"delete:{OldId}");
        _images.Verify(s => s.DeleteImageAsync(OldId, CancellationToken.None), Times.Once);
        _images.Verify(s => s.DeleteImageAsync(NewId, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_WhenReplacementSaveFails_ShouldDeleteOnlyNewImage()
    {
        var brand = ExistingBrand();
        using var stream = new MemoryStream();
        FailSave(new InvalidOperationException("Save failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateBrandAsync(brand.Id, UpdateDto(), Image(stream)));

        _events.Should().Equal("upload", "begin", "save-failed", "rollback", $"delete:{NewId}");
        _images.Verify(s => s.DeleteImageAsync(OldId, It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoCommit();
    }

    [Fact]
    public async Task Update_WhenOldImageCleanupFails_ShouldStillReturnSuccessfulUpdate()
    {
        var brand = ExistingBrand();
        using var stream = new MemoryStream();
        _images.Setup(s => s.DeleteImageAsync(OldId, CancellationToken.None)).ThrowsAsync(new InvalidOperationException("Cleanup failed"));

        var result = await _service.UpdateBrandAsync(brand.Id, UpdateDto(), Image(stream));

        result.LogoUrl.Should().Be(NewUrl);
        _uow.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
        _images.Verify(s => s.DeleteImageAsync(OldId, CancellationToken.None), Times.Once);
        _images.Verify(s => s.DeleteImageAsync(NewId, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Delete_WhenBrandHasProducts_ShouldRejectWithoutDeletingAnything()
    {
        var brand = ExistingBrand();
        _repo.Setup(r => r.HasProductsAsync(brand.Id, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() => _service.DeleteBrandAsync(brand.Id));

        _repo.Verify(r => r.HasProductsAsync(brand.Id, It.IsAny<CancellationToken>()), Times.Once);
        _repo.Verify(r => r.Delete(It.IsAny<Brand>()), Times.Never);
        _uow.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoImageDeletion();
    }

    [Fact]
    public async Task Delete_WhenSaveFails_ShouldNotDeleteOldImage()
    {
        var brand = ExistingBrand();
        _repo.Setup(r => r.HasProductsAsync(brand.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        FailSave(new InvalidOperationException("Save failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DeleteBrandAsync(brand.Id));

        _repo.Verify(r => r.Delete(brand), Times.Once);
        _uow.Verify(u => u.RollbackAsync(CancellationToken.None), Times.Once);
        VerifyNoCommit();
        VerifyNoImageDeletion();
    }

    [Fact]
    public async Task DeleteLogo_WhenSuccessful_ShouldClearReferencesAndCommitBeforeCloudinaryDelete()
    {
        var brand = ExistingBrand();

        await _service.DeleteBrandLogoAsync(brand.Id);

        brand.LogoUrl.Should().BeNull();
        brand.LogoPublicId.Should().BeNull();
        _repo.Verify(r => r.Delete(It.IsAny<Brand>()), Times.Never);
        _events.Should().Equal("begin", "save", "commit", $"delete:{OldId}");
    }

    [Fact]
    public async Task Update_WhenCommitOutcomeIsUncertain_ShouldPreserveBothLogos()
    {
        var brand = ExistingBrand();
        using var stream = new MemoryStream();
        var error = new InvalidOperationException("Commit outcome unknown");
        _uow.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ThrowsAsync(error);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateBrandAsync(brand.Id, UpdateDto(), Image(stream)));

        actual.Should().BeSameAs(error);
        VerifyNoImageDeletion();
    }

    [Fact]
    public async Task Update_WhenConcurrencyConflictOccurs_ShouldRollbackAndDeleteOnlyNewLogo()
    {
        var brand = ExistingBrand();
        using var stream = new MemoryStream();
        var error = new ConflictException("Concurrent update");
        FailSave(error);

        var actual = await Assert.ThrowsAsync<ConflictException>(() => _service.UpdateBrandAsync(brand.Id, UpdateDto(), Image(stream)));

        actual.Should().BeSameAs(error);
        _events.Should().Equal("upload", "begin", "save-failed", "rollback", $"delete:{NewId}");
        _images.Verify(s => s.DeleteImageAsync(OldId, It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoCommit();
    }

    [Fact]
    public async Task Create_WhenRequestCancelledAfterSave_ShouldRollbackAndCleanUpNewLogo()
    {
        using var stream = new MemoryStream();
        using var cts = new CancellationTokenSource();
        _uow.Setup(u => u.SaveChangesAsync(cts.Token))
            .Callback(() => { _events.Add("save"); cts.Cancel(); }).ReturnsAsync(1);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _service.CreateBrandAsync(CreateDto(), Image(stream), cts.Token));

        _events.Should().Equal("upload", "begin", "add", "save", "rollback", $"delete:{NewId}");
        _uow.Verify(u => u.RollbackAsync(CancellationToken.None), Times.Once);
        _images.Verify(s => s.DeleteImageAsync(NewId, CancellationToken.None), Times.Once);
        VerifyNoCommit();
    }

    [Fact]
    public async Task DeleteLogo_WhenAlreadyEmpty_ShouldNotStartTransaction()
    {
        var brand = ExistingBrand();
        brand.LogoUrl = null;
        brand.LogoPublicId = null;

        await _service.DeleteBrandLogoAsync(brand.Id);

        _uow.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        VerifyNoCommit();
        VerifyNoImageDeletion();
    }
}
