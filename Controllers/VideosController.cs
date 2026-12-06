using System.Diagnostics;
using Ins4ImageStudio.Data;
using Ins4ImageStudio.Models;
using Ins4ImageStudio.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Ins4ImageStudio.Controllers;

[ApiController]
[Route("api/videos")]
public sealed class VideosController(
    IVideoGenerationService videoGeneration,
    ImageStudioDbContext db,
    IRuntimeAiSettingsService runtimeSettings,
    ICurrentUser currentUser,
    IPrivateMediaStorage storage,
    IUsageQuotaService quotas,
    ILogger<VideosController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Recent(CancellationToken cancellationToken)
    {
        var videos = await db.GeneratedVideos
            .AsNoTracking()
            .OrderByDescending(video => video.CreatedAtUtc)
            .Take(24)
            .Select(video => new
            {
                video.Id,
                video.Name,
                video.Category,
                video.Prompt,
                video.DurationSeconds,
                video.Resolution,
                video.AspectRatio,
                video.FileSizeBytes,
                video.CreatedAtUtc,
                Url = "/api/media/videos/" + video.FileName
            })
            .ToListAsync(cancellationToken);

        return Ok(videos);
    }

    [HttpPost("generate")]
    [EnableRateLimiting("video-generation")]
    public async Task<IActionResult> Generate(
        [FromBody] GenerateVideoRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.ConfirmPaidGeneration)
        {
            return BadRequest(new
            {
                success = false,
                error = "برای ادامه، تأیید کنید که ساخت ویدئو هزینه دارد."
            });
        }

        if (request.DurationSeconds is not (5 or 10))
        {
            return BadRequest(new { success = false, error = "مدت ویدئو باید ۵ یا ۱۰ ثانیه باشد." });
        }

        var requestId = Guid.NewGuid();
        var stopwatch = Stopwatch.StartNew();
        string? savedPath = null;

        try
        {
            await using var quotaLease = await quotas.ReserveAsync(currentUser.UserId!, "video", 1, cancellationToken);
            var aiSettings = await runtimeSettings.GetAsync(cancellationToken);
            var createdAtUtc = DateTime.UtcNow;
            var category = string.IsNullOrWhiteSpace(request.Category)
                ? "فیلم‌های هوش مصنوعی"
                : request.Category.Trim();
            var videoName = string.IsNullOrWhiteSpace(request.Name)
                ? $"ویدئو {createdAtUtc:yyyy-MM-dd HH-mm-ss}"
                : request.Name.Trim();

            GeneratedImageData? mannequinReference = null;
            var prompt = request.Prompt.Trim();
            if (request.MannequinId is Guid mannequinId)
            {
                var mannequin = await db.Mannequins.AsNoTracking()
                    .FirstOrDefaultAsync(item => item.Id == mannequinId, cancellationToken);
                if (mannequin is null)
                    return BadRequest(new { success = false, error = "مانکن انتخاب‌شده در کتابخانه پیدا نشد؛ دوباره انتخابش کن." });

                var mannequinPath = storage.GetPath(currentUser.UserId!, "mannequins", mannequin.FileName);
                if (!System.IO.File.Exists(mannequinPath))
                    await storage.MoveLegacyFileAsync(currentUser.UserId!, "mannequins", mannequin.FileName, cancellationToken);
                if (!System.IO.File.Exists(mannequinPath))
                    return StatusCode(StatusCodes.Status500InternalServerError,
                        new { success = false, error = "فایل عکس مانکن در فضای ذخیره‌سازی پیدا نشد." });

                mannequinReference = ConfigurableImageGenerationService.IdentifyImage(
                    await System.IO.File.ReadAllBytesAsync(mannequinPath, cancellationToken));
                prompt += "\n\nUse the attached mannequin reference photo; preserve the same mannequin's appearance and proportions and show it wearing the described product throughout the video.";
                if (prompt.Length > 2000)
                    return BadRequest(new { success = false, error = "توضیح فیلم با دستور استفاده از مانکن از ۲۰۰۰ نویسه بیشتر شد؛ متن را کوتاه‌تر کن." });
            }

            var generated = await videoGeneration.GenerateAsync(
                prompt,
                request.DurationSeconds,
                request.Resolution,
                request.AspectRatio,
                mannequinReference,
                cancellationToken);
            await quotaLease.CompleteAsync(cancellationToken: cancellationToken);

            var fileName = $"{requestId:N}{generated.Extension}";
            savedPath = storage.GetPath(currentUser.UserId!, "videos", fileName);
            await System.IO.File.WriteAllBytesAsync(savedPath, generated.Bytes, cancellationToken);

            var video = new GeneratedVideo
            {
                Id = requestId,
                Name = videoName,
                Category = category,
                Prompt = prompt,
                FileName = fileName,
                ContentType = generated.ContentType,
                Model = aiSettings.VideoModel,
                DurationSeconds = request.DurationSeconds,
                Resolution = request.Resolution,
                AspectRatio = request.AspectRatio,
                FileSizeBytes = generated.Bytes.LongLength,
                CreatedAtUtc = createdAtUtc
            };

            db.GeneratedVideos.Add(video);
            await db.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "Video generation {RequestId} completed in {DurationMs} ms with HTTP {StatusCode} and {VideoBytes} bytes.",
                requestId,
                stopwatch.ElapsedMilliseconds,
                StatusCodes.Status200OK,
                generated.Bytes.LongLength);

            decimal? pricePerSecond = aiSettings.VideoProvider switch
            {
                "Cloudflare" when request.Resolution == "720p" => 0.07m,
                "Cloudflare" when request.Resolution == "480p" => 0.05m,
                "Google" when request.Resolution == "720p" => 0.10m,
                _ => null
            };
            return Ok(new
            {
                success = true,
                id = video.Id,
                name = video.Name,
                category = video.Category,
                url = $"/api/media/videos/{fileName}",
                contentType = video.ContentType,
                durationSeconds = video.DurationSeconds,
                resolution = video.Resolution,
                aspectRatio = video.AspectRatio,
                estimatedCostUsd = pricePerSecond * video.DurationSeconds,
                fileSizeBytes = video.FileSizeBytes,
                createdAtUtc = video.CreatedAtUtc
            });
        }
        catch (ImageProviderException ex)
        {
            logger.LogWarning(ex, "Mannequin reference for video generation {RequestId} could not be loaded.", requestId);
            TryDelete(savedPath);
            return StatusCode(ex.HttpStatusCode, new { success = false, error = ex.PublicMessage, requestId });
        }
        catch (VideoProviderException ex)
        {
            logger.LogWarning(
                "Video generation {RequestId} failed in {DurationMs} ms with HTTP {StatusCode}.",
                requestId,
                stopwatch.ElapsedMilliseconds,
                ex.HttpStatusCode);
            TryDelete(savedPath);
            return StatusCode(ex.HttpStatusCode, new { success = false, error = ex.PublicMessage, requestId });
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Video generation {RequestId} timed out after {DurationMs} ms.", requestId, stopwatch.ElapsedMilliseconds);
            TryDelete(savedPath);
            return StatusCode(StatusCodes.Status504GatewayTimeout,
                new { success = false, error = "ساخت ویدئو بیش از حد طول کشید. دوباره تلاش کنید.", requestId });
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Could not reach Cloudflare while generating video {RequestId}.", requestId);
            TryDelete(savedPath);
            return StatusCode(StatusCodes.Status502BadGateway,
                new { success = false, error = "ارتباط با سرویس ساخت ویدئو برقرار نشد.", requestId });
        }
        catch (UsageQuotaExceededException ex)
        {
            TryDelete(savedPath);
            return StatusCode(StatusCodes.Status429TooManyRequests, new { success = false, error = ex.Message, requestId });
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Could not save metadata for generated video {RequestId}.", requestId);
            TryDelete(savedPath);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, error = "ویدئو ساخته شد، اما ذخیرهٔ مشخصات آن در پایگاه داده ناموفق بود.", requestId });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Video generation {RequestId} failed.", requestId);
            TryDelete(savedPath);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, error = "هنگام ساخت یا ذخیرهٔ ویدئو خطایی رخ داد.", requestId });
        }
    }

    private static void TryDelete(string? path)
    {
        if (path is null)
        {
            return;
        }

        try
        {
            System.IO.File.Delete(path);
        }
        catch (IOException)
        {
            // Preserve the original error; file cleanup is best-effort.
        }
        catch (UnauthorizedAccessException)
        {
            // Preserve the original error; file cleanup is best-effort.
        }
    }
}
