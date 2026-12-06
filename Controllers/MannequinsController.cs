using Ins4ImageStudio.Data;
using Ins4ImageStudio.Models;
using Ins4ImageStudio.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Ins4ImageStudio.Controllers;

[ApiController]
[Route("api/mannequins")]
public sealed class MannequinsController(
    ImageStudioDbContext db,
    ICurrentUser currentUser,
    IPrivateMediaStorage storage,
    ILogger<MannequinsController> logger) : ControllerBase
{
    private const long MaximumImageBytes = 10L * 1024 * 1024;

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var mannequins = await db.Mannequins.AsNoTracking()
            .OrderByDescending(item => item.CreatedAtUtc)
            .Select(item => new
            {
                item.Id,
                item.Name,
                item.ContentType,
                item.FileSizeBytes,
                item.CreatedAtUtc,
                Url = "/api/media/mannequins/" + item.FileName
            })
            .ToListAsync(cancellationToken);

        return Ok(mannequins);
    }

    [HttpPost]
    [EnableRateLimiting("prompt-planning")]
    [RequestSizeLimit(MaximumImageBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaximumImageBytes + 64 * 1024)]
    public async Task<IActionResult> Upload(
        [FromForm] UploadMannequinRequest request,
        CancellationToken cancellationToken)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
            return BadRequest(new { success = false, error = "نام مانکن را وارد کن (حداکثر ۱۲۰ نویسه)." });

        if (request.Image is null || request.Image.Length is <= 0 or > MaximumImageBytes)
            return BadRequest(new { success = false, error = "یک تصویر JPG، PNG یا WebP کوچک‌تر از ۱۰ مگابایت انتخاب کن." });

        var extension = Path.GetExtension(request.Image.FileName).ToLowerInvariant();
        if (extension is not (".jpg" or ".jpeg" or ".png" or ".webp"))
            return BadRequest(new { success = false, error = "فرمت مانکن باید JPG، PNG یا WebP باشد." });

        var bytes = new byte[(int)request.Image.Length];
        await using (var stream = request.Image.OpenReadStream())
        {
            await stream.ReadExactlyAsync(bytes, cancellationToken);
        }

        GeneratedImageData imageData;
        try
        {
            imageData = ConfigurableImageGenerationService.IdentifyImage(bytes);
        }
        catch (ImageProviderException ex)
        {
            return BadRequest(new { success = false, error = ex.PublicMessage });
        }

        var id = Guid.NewGuid();
        var fileName = $"{id:N}{imageData.Extension}";
        var savedPath = storage.GetPath(currentUser.UserId!, "mannequins", fileName);

        try
        {
            await System.IO.File.WriteAllBytesAsync(savedPath, imageData.Bytes, cancellationToken);
            var mannequin = new Mannequin
            {
                Id = id,
                Name = name,
                FileName = fileName,
                ContentType = imageData.ContentType,
                FileSizeBytes = imageData.Bytes.LongLength,
                CreatedAtUtc = DateTime.UtcNow
            };

            db.Mannequins.Add(mannequin);
            await db.SaveChangesAsync(cancellationToken);
            return Ok(new
            {
                success = true,
                mannequin.Id,
                mannequin.Name,
                mannequin.ContentType,
                mannequin.FileSizeBytes,
                mannequin.CreatedAtUtc,
                url = $"/api/media/mannequins/{fileName}"
            });
        }
        catch (Exception ex)
        {
            try { System.IO.File.Delete(savedPath); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            logger.LogError(ex, "Saving mannequin {MannequinId} failed.", id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, error = "ذخیرهٔ مانکن انجام نشد. اتصال پایگاه داده و فضای دیسک را بررسی کن." });
        }
    }

    public sealed class UploadMannequinRequest
    {
        public string? Name { get; set; }
        public IFormFile? Image { get; set; }
    }
}
