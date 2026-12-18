using ECommerce.Application.DTOs.Brands;
using ECommerce.Application.Interfaces.Catalog;
using ECommerce.Application.Interfaces.Images;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ECommerce.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class BrandsController : ControllerBase
    {
        private readonly IBrandService _brandService;

        public BrandsController(IBrandService brandService)
        {
            _brandService = brandService;
        }

        [HttpGet]
        [AllowAnonymous]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetAllBrands(
            CancellationToken cancellationToken)
        {
            var includeInactive = User.IsInRole("Admin");

            var result = await _brandService.GetAllBrandsAsync(
                includeInactive,
                cancellationToken);

            return Ok(result);
        }

        [HttpGet("{id:guid}")]
        [AllowAnonymous]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetBrandById(
            Guid id,
            CancellationToken cancellationToken)
        {
            var includeInactive = User.IsInRole("Admin");

            var result = await _brandService.GetBrandByIdAsync(
                id,
                includeInactive,
                cancellationToken);

            return Ok(result);
        }

        [HttpPost]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> CreateBrand(
            [FromForm] CreateBrandDto dto,
            IFormFile? file,
            CancellationToken cancellationToken)
        {
            await using var stream = file?.OpenReadStream();

            var logo = stream is not null && file is not null
                ? new ImageUploadFile(stream, file.FileName)
                : null;

            var result = await _brandService.CreateBrandAsync(
                dto,
                logo,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetBrandById),
                new { id = result.Id },
                result);
        }

        [HttpPut("{id:guid}")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> UpdateBrand(
            Guid id,
            [FromForm] UpdateBrandDto dto,
            IFormFile? file,
            CancellationToken cancellationToken)
        {
            await using var stream = file?.OpenReadStream();

            var logo = stream is not null && file is not null
                ? new ImageUploadFile(stream, file.FileName)
                : null;

            var result = await _brandService.UpdateBrandAsync(
                id,
                dto,
                logo,
                cancellationToken);

            return Ok(result);
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeleteBrand(
            Guid id,
            CancellationToken cancellationToken)
        {
            await _brandService.DeleteBrandAsync(
                id,
                cancellationToken);

            return NoContent();
        }

        [HttpDelete("{id:guid}/logo")]
        public async Task<IActionResult> DeleteBrandLogo(
            Guid id,
            CancellationToken cancellationToken)
        {
            await _brandService.DeleteBrandLogoAsync(
                id,
                cancellationToken);

            return NoContent();
        }
    }
}
