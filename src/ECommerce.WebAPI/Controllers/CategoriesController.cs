using ECommerce.Application.DTOs.Categories;
using ECommerce.Application.Interfaces.Categories;
using ECommerce.Application.Interfaces.Images;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class CategoriesController : ControllerBase
    {
        private readonly ICategoryService _categoryService;

        public CategoriesController(ICategoryService categoryService)
        {
            _categoryService = categoryService;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetAllCategories(
            CancellationToken cancellationToken)
        {
            var result = await _categoryService.GetAllCategoriesAsync(
                cancellationToken);

            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetCategoryById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var result = await _categoryService.GetCategoryByIdAsync(
                id,
                cancellationToken);

            return Ok(result);
        }

        [HttpPost]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> CreateCategory(
            [FromForm] CreateCategoryDto dto,
            IFormFile? file,
            CancellationToken cancellationToken)
        {
            await using var stream = file?.OpenReadStream();

            var image = stream is not null && file is not null
                ? new ImageUploadFile(stream, file.FileName)
                : null;

            var result = await _categoryService.CreateCategoryAsync(
                dto,
                image,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetCategoryById),
                new { id = result.Id },
                result);
        }

        [HttpPut("{id:guid}")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> UpdateCategory(
            Guid id,
            [FromForm] UpdateCategoryDto dto,
            IFormFile? file,
            CancellationToken cancellationToken)
        {
            await using var stream = file?.OpenReadStream();

            var image = stream is not null && file is not null
                ? new ImageUploadFile(stream, file.FileName)
                : null;

            var result = await _categoryService.UpdateCategoryAsync(
                id,
                dto,
                image,
                cancellationToken);

            return Ok(result);
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeleteCategory(
            Guid id,
            CancellationToken cancellationToken)
        {
            await _categoryService.DeleteCategoryAsync(
                id,
                cancellationToken);

            return NoContent();
        }

        [HttpDelete("{id:guid}/image")]
        public async Task<IActionResult> DeleteCategoryImage(
            Guid id,
            CancellationToken cancellationToken)
        {
            await _categoryService.DeleteCategoryImageAsync(
                id,
                cancellationToken);

            return NoContent();
        }
    }
}
