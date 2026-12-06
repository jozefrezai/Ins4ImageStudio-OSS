using Ins4ImageStudio.Data;
using Ins4ImageStudio.Models;
using Ins4ImageStudio.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Ins4ImageStudio.Controllers;

[ApiController]
[Route("api/instagram-posts")]
public sealed class InstagramPostsController(
    ImageStudioDbContext db,
    IInstagramCaptionService captions,
    IInstagramPublishingService publisher,
    ICurrentUser currentUser,
    IUsageQuotaService quotas,
    ILogger<InstagramPostsController> logger) : ControllerBase
{
    [HttpGet("latest")]
    public async Task<IActionResult> Latest(CancellationToken cancellationToken)
    {
        var draft = await db.InstagramPostDrafts.AsNoTracking()
            .OrderByDescending(item => item.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (draft is null) return NoContent();
        var response = ToResponse(draft);
        return Ok(response);
    }

    [HttpPost("{id:guid}/publish")]
    [EnableRateLimiting("video-generation")]
    public async Task<IActionResult> Publish(Guid id, [FromBody] PublishInstagramDraftRequest request, CancellationToken cancellationToken)
    {
        if (!request.ConfirmPublication)
            return BadRequest(new { success = false, error = "انتشار نهایی را تأیید کن." });
        if (request.Language is not ("fa" or "en" or "ar"))
            return BadRequest(new { success = false, error = "زبان کپشن معتبر نیست." });

        if (request.Schedule && (request.DueAtUtc is null || request.DueAtUtc <= DateTime.UtcNow))
            return BadRequest(new { success = false, error = "Schedule time must be in the future." });
        var draft = await db.InstagramPostDrafts.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (draft is null) return NotFound(new { success = false, error = "پیش‌نویس پیدا نشد." });
        if (draft.PublishedAtUtc is not null)
            return Conflict(new { success = false, error = "این پیش‌نویس قبلاً منتشر شده است.", draft.InstagramMediaId });
        var postTypes = (request.PostTypes ?? ["post"]).Distinct(StringComparer.Ordinal).ToArray();
        if (postTypes.Length == 0 || postTypes.Any(type => type is not ("post" or "story" or "reel")))
            return BadRequest(new { success = false, error = "حداقل یک قالب معتبر Instagram انتخاب کن." });
        if (postTypes.Contains("reel", StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(request.VideoFileName)
                || !await db.GeneratedVideos.AsNoTracking().AnyAsync(video => video.FileName == request.VideoFileName
                    && video.Category == draft.Category && video.Name == draft.Product
                    && (video.ContentType == "video/mp4" || video.ContentType == "video/quicktime"), cancellationToken))
                return BadRequest(new { success = false, error = "برای انتشار ریلز، ویدئویی ذخیره‌شده از همین محصول انتخاب کن." });
        }

        var startedAt = DateTime.UtcNow;
        var claimed = await db.InstagramPostDrafts
            .Where(item => item.Id == id && item.PublishedAtUtc == null && item.PublishingStartedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.PublishingStartedAtUtc, startedAt), cancellationToken);
        if (claimed != 1)
            return Conflict(new { success = false, error = "انتشار همین پیش‌نویس در حال انجام است یا قبلاً منتشر شده." });

        await db.Entry(draft).ReloadAsync(cancellationToken);
        try
        {
            var mediaId = await publisher.PublishCarouselAsync(draft, request.Language, request.Schedule, request.DueAtUtc,
                postTypes, request.VideoFileName, request.ReelShouldShareToFeed, cancellationToken);
            draft.InstagramMediaId = mediaId;
            draft.PublishedAtUtc = DateTime.UtcNow;
            draft.ScheduledForUtc = request.Schedule ? request.DueAtUtc!.Value.ToUniversalTime() : null;
            draft.PublishingStartedAtUtc = null;
            await db.SaveChangesAsync(cancellationToken);
            return Ok(new { success = true, mediaId, provider = mediaId.StartsWith("buffer:", StringComparison.Ordinal) ? "Buffer" : "Meta", scheduledForUtc = draft.ScheduledForUtc, publishedAtUtc = draft.PublishedAtUtc });
        }
        catch (InstagramPublishingException ex)
        {
            if (!ex.OutcomeUnknown)
            {
                draft.PublishingStartedAtUtc = null;
                await db.SaveChangesAsync(CancellationToken.None);
            }
            return StatusCode(ex.StatusCode, new { success = false, error = ex.Message, outcomeUnknown = ex.OutcomeUnknown });
        }
        catch (BufferPublishingException ex)
        {
            if (!ex.OutcomeUnknown)
            {
                draft.PublishingStartedAtUtc = null;
                await db.SaveChangesAsync(CancellationToken.None);
            }
            return StatusCode(ex.StatusCode, new { success = false, error = ex.Message, outcomeUnknown = ex.OutcomeUnknown });
        }
        catch (Exception ex)
        {
            draft.PublishingStartedAtUtc = null;
            await db.SaveChangesAsync(CancellationToken.None);
            logger.LogError(ex, "Could not publish Instagram draft {DraftId}.", draft.Id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, error = "انتشار پست ناموفق بود." });
        }
    }

    private object ToResponse(InstagramPostDraft draft)
    {
        var package = JsonSerializer.Deserialize<InstagramCaptionPackage>(draft.CaptionPackageJson,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var fileNames = JsonSerializer.Deserialize<string[]>(draft.ImageFileNamesJson,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
        var images = fileNames.Select((fileName, index) => new
        {
            id = index + 1,
            url = $"/api/media/publish/{Uri.EscapeDataString(Path.GetFileName(fileName))}"
        }).ToArray();
        return new
        {
            success = true,
            draftId = draft.Id,
            category = draft.Category,
            product = draft.Product,
            package,
            publishedAtUtc = draft.PublishedAtUtc,
            scheduledForUtc = draft.ScheduledForUtc,
            instagramMediaId = draft.InstagramMediaId,
            publishingOutcomeUnknown = draft.PublishingStartedAtUtc is not null,
            canPublish = draft.PublishedAtUtc is null && draft.PublishingStartedAtUtc is null && images.Length is >= 1 and <= 20,
            images
        };
    }

    [HttpPost("create")]
    [EnableRateLimiting("prompt-planning")]
    public async Task<IActionResult> Create([FromBody] CreateInstagramPostRequest request, CancellationToken cancellationToken)
    {
        if (!request.ConfirmApiUse)
            return BadRequest(new { success = false, error = "استفاده از مدل زبانی برای نوشتن کپشن را تأیید کن." });
        var selectedImageIds = request.ImageIds ?? [];
        if (selectedImageIds.Length > 20 || selectedImageIds.Any(id => id == Guid.Empty)
            || selectedImageIds.Distinct().Count() != selectedImageIds.Length)
            return BadRequest(new { success = false, error = "برای پست حداکثر ۲۰ عکس یکتا انتخاب کن." });

        GeneratedImage[] carouselImages;
        string category;
        string product;
        if (selectedImageIds.Length > 0)
        {
            var selectedRows = await db.GeneratedImages.AsNoTracking()
                .Where(image => selectedImageIds.Contains(image.Id))
                .ToListAsync(cancellationToken);
            if (selectedRows.Count != selectedImageIds.Length)
                return NotFound(new { success = false, error = "یکی از عکس‌های انتخاب‌شده دیگر در کتابخانه پیدا نشد؛ فهرست را تازه کن." });

            var rowsById = selectedRows.ToDictionary(image => image.Id);
            carouselImages = selectedImageIds.Select(id => rowsById[id]).ToArray();
            category = string.IsNullOrWhiteSpace(request.Category)
                ? CompactLabel(carouselImages.Select(image => image.Category), 80)
                : request.Category.Trim();
            product = string.IsNullOrWhiteSpace(request.Product)
                ? CompactLabel(carouselImages.Select(image => image.Name), 120)
                : request.Product.Trim();
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.Category) || string.IsNullOrWhiteSpace(request.Product)
                || request.Category.Length > 80 || request.Product.Length > 120)
                return BadRequest(new { success = false, error = "دسته و محصول معتبر نیستند." });

            category = request.Category.Trim();
            product = request.Product.Trim();
            var images = await db.GeneratedImages.AsNoTracking()
                .Where(image => image.Category == category
                    && (image.Name == product || image.Name.StartsWith(product + " · ")))
                .OrderBy(image => image.CreatedAtUtc)
                .Take(4)
                .ToListAsync(cancellationToken);
            if (images.Count < 4)
                return BadRequest(new { success = false, error = "برای ساخت پیش‌نمایش از فهرست محصول، دست‌کم چهار عکس لازم است. برای انتخاب عکس‌های مشخص، از گام ساخت تصویر استفاده کن." });
            carouselImages = images.ToArray();
        }

        if (string.IsNullOrWhiteSpace(category) || category.Length > 80
            || string.IsNullOrWhiteSpace(product) || product.Length > 120)
            return BadRequest(new { success = false, error = "نام دسته یا محصولات انتخاب‌شده بیش از حد طولانی است." });
        try
        {
            await using var quotaLease = await quotas.ReserveAsync(currentUser.UserId!, "caption", 1, cancellationToken);
            var package = await captions.CreateAsync(
                category,
                product,
                carouselImages.Select(image => image.Prompt).ToArray(),
                cancellationToken);
            await quotaLease.CompleteAsync(cancellationToken: cancellationToken);
            var draftId = Guid.NewGuid();
            var publicImageFiles = await publisher.PrepareCarouselImagesAsync(
                currentUser.UserId!, carouselImages.Select(image => image.FileName).ToArray(), draftId, cancellationToken);
            var draft = new InstagramPostDraft
            {
                Id = draftId,
                Category = category,
                Product = product,
                CaptionPackageJson = JsonSerializer.Serialize(package, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                ImageFileNamesJson = JsonSerializer.Serialize(publicImageFiles, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                CreatedAtUtc = DateTime.UtcNow
            };
            db.InstagramPostDrafts.Add(draft);
            await db.SaveChangesAsync(cancellationToken);
            return Ok(new
            {
                success = true,
                draftId = draft.Id,
                category,
                product,
                canPublish = true,
                publishedAtUtc = (DateTime?)null,
                package,
                images = publicImageFiles.Select((fileName, index) => new
                {
                    id = carouselImages[index].Id,
                    url = $"/api/media/publish/{Uri.EscapeDataString(fileName)}",
                    width = 1080,
                    height = 1350,
                    createdAtUtc = carouselImages[index].CreatedAtUtc
                })
            });
        }
        catch (InstagramPublishingException ex)
        {
            return StatusCode(ex.StatusCode, new { success = false, error = ex.Message });
        }
        catch (UsageQuotaExceededException ex)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, error = ex.Message });
        }
        catch (ImageProviderException ex)
        {
            return StatusCode(ex.HttpStatusCode, new { success = false, error = ex.PublicMessage });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout, new { success = false, error = "ساخت کپشن بیش از زمان مجاز طول کشید." });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Instagram caption generation failed for {Category}/{Product}.", category, product);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, error = "ساخت پست اینستاگرامی ناموفق بود." });
        }
    }

    public sealed class CreateInstagramPostRequest
    {
        public string? Category { get; init; }
        public string? Product { get; init; }
        public Guid[]? ImageIds { get; init; }
        public bool ConfirmApiUse { get; init; }
    }

    private static string CompactLabel(IEnumerable<string> values, int maximumLength)
    {
        var value = string.Join("، ", values.Where(item => !string.IsNullOrWhiteSpace(item))
            .Distinct(StringComparer.Ordinal).Take(5));
        return value.Length <= maximumLength ? value : value[..maximumLength].TrimEnd();
    }

    public sealed class PublishInstagramDraftRequest
    {
        public string Language { get; init; } = "fa";
        public string[]? PostTypes { get; init; } = ["post"];
        public string? VideoFileName { get; init; }
        public bool ReelShouldShareToFeed { get; init; } = true;
        public bool ConfirmPublication { get; init; }
        public bool Schedule { get; init; }
        public DateTime? DueAtUtc { get; init; }
    }
}
