using System.Net;
using System.Text;
using System.Text.Json;
using Ins4ImageStudio.Data;
using Microsoft.EntityFrameworkCore;
using Ins4ImageStudio.Models;
using SkiaSharp;

namespace Ins4ImageStudio.Services;

public sealed class InstagramPublishingException(
    string message,
    int statusCode = StatusCodes.Status502BadGateway,
    bool outcomeUnknown = false)
    : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public bool OutcomeUnknown { get; } = outcomeUnknown;
}

public interface IInstagramPublishingService
{
    Task<IReadOnlyList<string>> PrepareCarouselImagesAsync(string userId, IReadOnlyList<string> sourceFiles, Guid draftId, CancellationToken cancellationToken);
    Task<string> PublishCarouselAsync(InstagramPostDraft draft, string language, bool schedule, DateTime? dueAtUtc,
        IReadOnlyList<string> postTypes, string? videoFileName, bool reelShouldShareToFeed, CancellationToken cancellationToken);
}

public sealed class InstagramPublishingService(
    ImageStudioDbContext db,
    IRuntimeAiSettingsService runtimeSettings,
    IHttpClientFactory httpClientFactory,
    ILogger<InstagramPublishingService> logger,
    BufferPublishingService bufferPublisher,
    ICurrentUser currentUser,
    IPrivateMediaStorage storage,
    IUserSocialConnectionsService socialConnections,
    IMediaShareLinks shareLinks) : IInstagramPublishingService
{
    private static readonly TimeSpan ContainerProcessingTimeout = TimeSpan.FromMinutes(4);
    private const long MaximumInstagramImageBytes = 8L * 1024 * 1024;

    public async Task<IReadOnlyList<string>> PrepareCarouselImagesAsync(
        string userId,
        IReadOnlyList<string> sourceFiles,
        Guid draftId,
        CancellationToken cancellationToken)
    {
        if (sourceFiles.Count is < 1 or > 20)
            throw new InstagramPublishingException("برای انتشار یک پست بین ۱ تا ۲۰ عکس لازم است.", StatusCodes.Status400BadRequest);

        var outputFiles = new List<string>(sourceFiles.Count);
        try
        {
            for (var index = 0; index < sourceFiles.Count; index++)
            {
                var sourceFileName = Path.GetFileName(sourceFiles[index]);
                var sourcePath = storage.GetPath(userId, "images", sourceFileName);
                if (!System.IO.File.Exists(sourcePath))
                    await storage.MoveLegacyFileAsync(userId, "images", sourceFileName, cancellationToken);
                if (!System.IO.File.Exists(sourcePath))
                    throw new InstagramPublishingException("یکی از عکس‌های این پیش‌نویس دیگر در پوشهٔ رسانه نیست.", StatusCodes.Status400BadRequest);

                using var source = SKBitmap.Decode(sourcePath);
                if (source is null || source.Width < 1 || source.Height < 1)
                    throw new InstagramPublishingException("یکی از عکس‌های محصول قابل تبدیل به JPEG نیست.", StatusCodes.Status400BadRequest);
                using var surface = SKSurface.Create(new SKImageInfo(1080, 1350, SKColorType.Rgba8888, SKAlphaType.Premul));
                if (surface is null)
                    throw new InstagramPublishingException("ساخت نسخهٔ JPEG عکس ناموفق بود.", StatusCodes.Status500InternalServerError);
                var canvas = surface.Canvas;
                canvas.Clear(SKColors.White);
                var scale = Math.Min(1080d / source.Width, 1350d / source.Height);
                var drawWidth = (float)(source.Width * scale);
                var drawHeight = (float)(source.Height * scale);
                var destination = new SKRect((1080 - drawWidth) / 2, (1350 - drawHeight) / 2,
                    (1080 + drawWidth) / 2, (1350 + drawHeight) / 2);
                using var sourceImage = SKImage.FromBitmap(source);
                canvas.DrawImage(sourceImage, destination, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
                canvas.Flush();
                var fileName = $"{draftId:N}-{index + 1}.jpg";
                var outputPath = storage.GetPath(userId, "publish", fileName);
                using var snapshot = surface.Snapshot();
                var jpegBytes = EncodeInstagramJpeg(snapshot);
                await using (var output = System.IO.File.Create(outputPath))
                    await output.WriteAsync(jpegBytes, cancellationToken);
                outputFiles.Add(fileName);
            }

            return outputFiles;
        }
        catch
        {
            foreach (var fileName in outputFiles) storage.Delete(userId, "publish", fileName);
            throw;
        }
    }

    public async Task<string> PublishCarouselAsync(
        InstagramPostDraft draft,
        string language,
        bool schedule,
        DateTime? dueAtUtc,
        IReadOnlyList<string> postTypes,
        string? videoFileName,
        bool reelShouldShareToFeed,
        CancellationToken cancellationToken)
    {
        if (postTypes.Count == 0 || postTypes.Any(type => type is not ("post" or "story" or "reel")))
            throw new InstagramPublishingException("حداقل یک قالب معتبر Instagram انتخاب کن.", StatusCodes.Status400BadRequest);
        if (string.IsNullOrWhiteSpace(currentUser.UserId) || draft.UserId != currentUser.UserId)
            throw new InstagramPublishingException("The draft does not belong to the signed-in account.", StatusCodes.Status404NotFound);
        if (postTypes.Contains("reel", StringComparer.Ordinal))
        {
            var safeVideoName = Path.GetFileName(videoFileName ?? string.Empty);
            if (safeVideoName != videoFileName || !await db.GeneratedVideos.AsNoTracking()
                    .AnyAsync(x => x.FileName == safeVideoName && x.Category == draft.Category && x.Name == draft.Product, cancellationToken))
                throw new InstagramPublishingException("Select a video from this product before publishing a reel.", StatusCodes.Status400BadRequest);
            var videoPath = storage.GetPath(draft.UserId!, "videos", safeVideoName);
            if (!System.IO.File.Exists(videoPath)) await storage.MoveLegacyFileAsync(draft.UserId!, "videos", safeVideoName, cancellationToken);
            if (!System.IO.File.Exists(videoPath)) throw new InstagramPublishingException("The selected video file is unavailable.", StatusCodes.Status404NotFound);
        }
        var provider = await socialConnections.GetPreferredProviderAsync(cancellationToken);
        var credentials = await socialConnections.GetForPublishingAsync(draft.UserId, provider, cancellationToken);
        var settings = await runtimeSettings.GetAsync(cancellationToken);
        if (credentials is null || string.IsNullOrWhiteSpace(credentials.AccessToken))
            throw new InstagramPublishingException($"Connect your {provider} account before publishing.", StatusCodes.Status503ServiceUnavailable);
        if (provider == "Buffer")
        {
            if (postTypes.Contains("reel", StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(videoFileName))
                    throw new InstagramPublishingException("برای انتشار ریلز، ویدئویی از همین محصول انتخاب کن.", StatusCodes.Status400BadRequest);
            }
            if (string.IsNullOrWhiteSpace(settings.InstagramPublicBaseUrl))
                throw new InstagramPublishingException("Configure the site's public HTTPS URL before publishing.", StatusCodes.Status503ServiceUnavailable);
            return await bufferPublisher.PublishAsync(draft, language, schedule, dueAtUtc, postTypes, videoFileName, reelShouldShareToFeed, cancellationToken);
        }
        if (postTypes.Any(type => type != "post"))
        {
            if (schedule)
                throw new InstagramPublishingException("زمان‌بندی فقط با Buffer پشتیبانی می‌شود؛ برای Meta انتشار فوری را انتخاب کنید.", StatusCodes.Status400BadRequest);
            return await PublishMetaFormatsAsync(draft, language, postTypes, videoFileName, reelShouldShareToFeed, credentials, settings.InstagramPublicBaseUrl, cancellationToken);
        }
        if (schedule)
            throw new InstagramPublishingException("زمان‌بندی با Buffer پشتیبانی می‌شود؛ برای Meta انتشار فوری را انتخاب کنید.", StatusCodes.Status400BadRequest);
        if (string.IsNullOrWhiteSpace(credentials.InstagramUserId)
            || string.IsNullOrWhiteSpace(settings.InstagramPublicBaseUrl))
        {
            throw new InstagramPublishingException(
                "تنظیمات Instagram Account ID، Access Token و نشانی عمومی HTTPS را در صفحه تنظیمات کامل کن.",
                StatusCodes.Status503ServiceUnavailable);
        }

        InstagramCaptionPackage? package;
        IReadOnlyList<string>? imageFiles;
        try
        {
            package = JsonSerializer.Deserialize<InstagramCaptionPackage>(draft.CaptionPackageJson, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            imageFiles = JsonSerializer.Deserialize<IReadOnlyList<string>>(draft.ImageFileNamesJson, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            throw new InstagramPublishingException("اطلاعات پیش‌نویس قابل خواندن نیست.", StatusCodes.Status500InternalServerError);
        }

        if (package is null || imageFiles is null || imageFiles.Count is < 1 or > 20 || language is not ("fa" or "en" or "ar"))
            throw new InstagramPublishingException("پیش‌نویس یا زبان انتخاب‌شده معتبر نیست.", StatusCodes.Status400BadRequest);
        if (package.AltTexts.Count != imageFiles.Count)
            throw new InstagramPublishingException("تعداد متن‌های جایگزین با عکس‌های پیش‌نویس برابر نیست.", StatusCodes.Status400BadRequest);

        var caption = BuildCaption(package, language);
        if (caption.EnumerateRunes().Count() > 2200)
            throw new InstagramPublishingException("کپشن و هشتگ‌ها از سقف ۲۲۰۰ نویسهٔ اینستاگرام بیشتر شده‌اند؛ متن را کوتاه‌تر کن.", StatusCodes.Status400BadRequest);

        var version = credentials.ApiVersion ?? "v26.0";
        var apiHost = credentials.LoginType == "Facebook" ? "https://graph.facebook.com" : "https://graph.instagram.com";
        var apiBase = $"{apiHost}/{version.Trim().TrimEnd('/')}/{Uri.EscapeDataString(credentials.InstagramUserId)}";
        var publicBaseUrl = settings.InstagramPublicBaseUrl.TrimEnd('/');
        var accessToken = credentials.AccessToken;
        string parentId;
        if (imageFiles.Count == 1)
        {
            var fileName = Path.GetFileName(imageFiles[0]);
            if (fileName != $"{draft.Id:N}-1.jpg")
                throw new InstagramPublishingException("فایل آماده‌شدهٔ پست معتبر نیست.", StatusCodes.Status400BadRequest);
            var imageUrl = PublicMediaUrl(draft.Id, fileName, publicBaseUrl);
            using var single = await SendGraphApiAsync(
                HttpMethod.Post,
                $"{apiBase}/media",
                new Dictionary<string, string> { ["image_url"] = imageUrl, ["caption"] = caption },
                accessToken,
                cancellationToken);
            parentId = RequireId(single, "ساخت پست تک‌عکس در Meta ناموفق بود.");
        }
        else
        {
            var childIds = new List<string>(imageFiles.Count);
            for (var index = 0; index < imageFiles.Count; index++)
            {
                var fileName = Path.GetFileName(imageFiles[index]);
                if (fileName != $"{draft.Id:N}-{index + 1}.jpg")
                    throw new InstagramPublishingException("فایل آماده‌شدهٔ کاروسل معتبر نیست.", StatusCodes.Status400BadRequest);

                var imageUrl = PublicMediaUrl(draft.Id, fileName, publicBaseUrl);
                using var child = await SendGraphApiAsync(
                    HttpMethod.Post,
                    $"{apiBase}/media",
                    new Dictionary<string, string>
                    {
                        ["image_url"] = imageUrl,
                        ["is_carousel_item"] = "true"
                    },
                    accessToken,
                    cancellationToken);
                childIds.Add(RequireId(child, "ساخت یکی از عکس‌های کاروسل در Meta ناموفق بود."));
            }

            foreach (var childId in childIds)
                await WaitForContainerAsync(apiHost, version, childId, accessToken, cancellationToken);

            using var parent = await SendGraphApiAsync(
                HttpMethod.Post,
                $"{apiBase}/media",
                new Dictionary<string, string>
                {
                    ["media_type"] = "CAROUSEL",
                    ["children"] = string.Join(',', childIds),
                    ["caption"] = caption
                },
                accessToken,
                cancellationToken);
            parentId = RequireId(parent, "ساخت پست کاروسل در Meta ناموفق بود.");
        }
        await WaitForContainerAsync(apiHost, version, parentId, accessToken, cancellationToken);

        using var published = await SendGraphApiAsync(
            HttpMethod.Post,
            $"{apiBase}/media_publish",
            new Dictionary<string, string> { ["creation_id"] = parentId },
            accessToken,
            cancellationToken);
        var mediaId = RequireId(published, "انتشار پست در اینستاگرام ناموفق بود.");
        logger.LogInformation("Instagram carousel draft {DraftId} published as media {MediaId}.", draft.Id, mediaId);
        return mediaId;
    }

    private async Task<string> PublishMetaFormatsAsync(
        InstagramPostDraft draft,
        string language,
        IReadOnlyList<string> postTypes,
        string? videoFileName,
        bool reelShouldShareToFeed,
        SocialPublishingCredentials credentials,
        string? configuredPublicBaseUrl,
        CancellationToken cancellationToken)
    {
        if (postTypes.Any(type => type is not ("post" or "story" or "reel")))
            throw new InstagramPublishingException("قالب انتشار انتخاب‌شده معتبر نیست.", StatusCodes.Status400BadRequest);
        if (string.IsNullOrWhiteSpace(credentials.InstagramUserId)
            || string.IsNullOrWhiteSpace(configuredPublicBaseUrl))
            throw new InstagramPublishingException(
                "تنظیمات Instagram Account ID، Access Token و نشانی عمومی HTTPS را کامل کنید.",
                StatusCodes.Status503ServiceUnavailable);

        InstagramCaptionPackage? package;
        IReadOnlyList<string>? imageFiles;
        try
        {
            package = JsonSerializer.Deserialize<InstagramCaptionPackage>(draft.CaptionPackageJson,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            imageFiles = JsonSerializer.Deserialize<IReadOnlyList<string>>(draft.ImageFileNamesJson,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            throw new InstagramPublishingException("اطلاعات پیش‌نمایش قابل خواندن نیست.", StatusCodes.Status500InternalServerError);
        }

        if (package is null || imageFiles is null || imageFiles.Count is < 1 or > 20
            || language is not ("fa" or "en" or "ar"))
            throw new InstagramPublishingException("پیش‌نویس یا زبان کپشن معتبر نیست.", StatusCodes.Status400BadRequest);
        var caption = BuildCaption(package, language);
        if (caption.EnumerateRunes().Count() > 2200)
            throw new InstagramPublishingException("کپشن از سقف ۲۲۰۰ نویسهٔ Instagram بیشتر است.", StatusCodes.Status400BadRequest);

        var publicVideoFileName = videoFileName;

        var apiHost = credentials.LoginType == "Facebook"
            ? "https://graph.facebook.com"
            : "https://graph.instagram.com";
        var version = credentials.ApiVersion ?? "v26.0";
        var apiBase = $"{apiHost}/{version.Trim().TrimEnd('/')}/{Uri.EscapeDataString(credentials.InstagramUserId)}";
        var publicBaseUrl = configuredPublicBaseUrl.TrimEnd('/');
        var sent = new List<(string Type, string Id)>();
        foreach (var type in postTypes)
        {
            try
            {
                var mediaId = type switch
                {
                    "post" => await PublishMetaFeedPostAsync(draft.Id, imageFiles, caption, apiHost, apiBase,
                        version, publicBaseUrl, credentials.AccessToken, cancellationToken),
                    "story" => await PublishMetaStoryAsync(draft.Id, imageFiles, apiHost, apiBase,
                        version, publicBaseUrl, credentials.AccessToken, cancellationToken),
                    "reel" => await PublishMetaReelAsync(draft.Id, publicVideoFileName!, caption, reelShouldShareToFeed,
                        apiHost, apiBase, version, publicBaseUrl, credentials.AccessToken, cancellationToken),
                    _ => throw new InstagramPublishingException("قالب انتشار انتخاب‌شده معتبر نیست.", StatusCodes.Status400BadRequest)
                };
                sent.Add((type, mediaId));
            }
            catch (Exception ex) when (sent.Count > 0)
            {
                var completed = string.Join("، ", sent.Select(item => $"{item.Type}: {item.Id}"));
                var statusCode = ex is InstagramPublishingException publishingException
                    ? publishingException.StatusCode
                    : StatusCodes.Status502BadGateway;
                throw new InstagramPublishingException(
                    $"بخشی از قالب‌ها منتشر شد ({completed})، اما {type} کامل نشد: {ex.Message} نتیجهٔ انتشار نامشخص است؛ پیش از تلاش دوباره Instagram را بررسی کنید.",
                    statusCode,
                    outcomeUnknown: true);
            }
        }

        logger.LogInformation("Meta published Instagram draft {DraftId} as {PostTypes}.", draft.Id,
            string.Join(",", sent.Select(item => item.Type)));
        if (sent.Count == 1 && sent[0].Type == "post") return sent[0].Id;
        var resultId = "meta:" + string.Join(",", sent.Select(item => $"{item.Type}:{item.Id}"));
        return resultId.Length <= 120 ? resultId : $"meta:{sent[0].Type}:{sent[0].Id}";
    }

    private async Task<string> PublishMetaFeedPostAsync(
        Guid draftId,
        IReadOnlyList<string> imageFiles,
        string caption,
        string apiHost,
        string apiBase,
        string version,
        string publicBaseUrl,
        string accessToken,
        CancellationToken cancellationToken)
    {
        string containerId;
        if (imageFiles.Count == 1)
        {
            var fileName = Path.GetFileName(imageFiles[0]);
            if (fileName != $"{draftId:N}-1.jpg")
                throw new InstagramPublishingException("فایل آماده‌شدهٔ پست معتبر نیست.", StatusCodes.Status400BadRequest);
            using var imageContainer = await SendGraphApiAsync(HttpMethod.Post, $"{apiBase}/media",
                new Dictionary<string, string>
                {
                    ["image_url"] = PublicMediaUrl(draftId, fileName, publicBaseUrl),
                    ["caption"] = caption
                }, accessToken, cancellationToken);
            containerId = RequireId(imageContainer, "ساخت پست تک‌عکس در Meta ناموفق بود.");
        }
        else
        {
            var childIds = new List<string>(imageFiles.Count);
            for (var index = 0; index < imageFiles.Count; index++)
            {
                var fileName = Path.GetFileName(imageFiles[index]);
                if (fileName != $"{draftId:N}-{index + 1}.jpg")
                    throw new InstagramPublishingException("فایل آماده‌شدهٔ کاروسل معتبر نیست.", StatusCodes.Status400BadRequest);
                using var child = await SendGraphApiAsync(HttpMethod.Post, $"{apiBase}/media",
                    new Dictionary<string, string>
                    {
                        ["image_url"] = PublicMediaUrl(draftId, fileName, publicBaseUrl),
                        ["is_carousel_item"] = "true"
                    }, accessToken, cancellationToken);
                childIds.Add(RequireId(child, "ساخت یکی از عکس‌های کاروسل در Meta ناموفق بود."));
            }

            foreach (var childId in childIds)
                await WaitForContainerAsync(apiHost, version, childId, accessToken, cancellationToken);
            using var parent = await SendGraphApiAsync(HttpMethod.Post, $"{apiBase}/media",
                new Dictionary<string, string>
                {
                    ["media_type"] = "CAROUSEL",
                    ["children"] = string.Join(',', childIds),
                    ["caption"] = caption
                }, accessToken, cancellationToken);
            containerId = RequireId(parent, "ساخت پست کاروسل در Meta ناموفق بود.");
        }

        return await PublishMetaContainerAsync(apiHost, apiBase, version, containerId, accessToken, cancellationToken);
    }

    private async Task<string> PublishMetaStoryAsync(
        Guid draftId,
        IReadOnlyList<string> imageFiles,
        string apiHost,
        string apiBase,
        string version,
        string publicBaseUrl,
        string accessToken,
        CancellationToken cancellationToken)
    {
        var fileName = Path.GetFileName(imageFiles[0]);
        if (fileName != $"{draftId:N}-1.jpg")
            throw new InstagramPublishingException("فایل آماده‌شدهٔ استوری معتبر نیست.", StatusCodes.Status400BadRequest);
        using var container = await SendGraphApiAsync(HttpMethod.Post, $"{apiBase}/media",
            new Dictionary<string, string>
            {
                ["media_type"] = "STORIES",
                ["image_url"] = PublicMediaUrl(draftId, fileName, publicBaseUrl)
            }, accessToken, cancellationToken);
        var containerId = RequireId(container, "ساخت استوری در Meta ناموفق بود.");
        return await PublishMetaContainerAsync(apiHost, apiBase, version, containerId, accessToken, cancellationToken);
    }

    private async Task<string> PublishMetaReelAsync(
        Guid draftId,
        string videoFileName,
        string caption,
        bool shareToFeed,
        string apiHost,
        string apiBase,
        string version,
        string publicBaseUrl,
        string accessToken,
        CancellationToken cancellationToken)
    {
        using var container = await SendGraphApiAsync(HttpMethod.Post, $"{apiBase}/media",
            new Dictionary<string, string>
            {
                ["media_type"] = "REELS",
                ["video_url"] = PublicMediaUrl(draftId, videoFileName, publicBaseUrl, "videos"),
                ["caption"] = caption,
                ["share_to_feed"] = shareToFeed ? "true" : "false"
            }, accessToken, cancellationToken);
        var containerId = RequireId(container, "ساخت محفظهٔ ریلز در Meta ناموفق بود.");
        return await PublishMetaContainerAsync(apiHost, apiBase, version, containerId, accessToken, cancellationToken);
    }

    private async Task<string> PublishMetaContainerAsync(
        string apiHost,
        string apiBase,
        string version,
        string containerId,
        string accessToken,
        CancellationToken cancellationToken)
    {
        await WaitForContainerAsync(apiHost, version, containerId, accessToken, cancellationToken);
        try
        {
            using var published = await SendGraphApiAsync(HttpMethod.Post, $"{apiBase}/media_publish",
                new Dictionary<string, string> { ["creation_id"] = containerId }, accessToken, cancellationToken);
            return RequireId(published, "Meta پاسخ قطعی برای انتشار برنگرداند.");
        }
        catch (HttpRequestException)
        {
            throw new InstagramPublishingException(
                "ارتباط هنگام نهایی‌کردن انتشار قطع شد؛ نتیجه نامشخص است و باید ابتدا Instagram را بررسی کنید.",
                StatusCodes.Status502BadGateway,
                outcomeUnknown: true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InstagramPublishingException(
                "درخواست انتشار Meta زمان‌بر شد و نتیجه نامشخص است؛ پیش از تلاش دوباره Instagram را بررسی کنید.",
                StatusCodes.Status504GatewayTimeout,
                outcomeUnknown: true);
        }
        catch (InstagramPublishingException ex) when (ex.StatusCode >= 500)
        {
            throw new InstagramPublishingException(
                $"Meta پاسخ قطعی برای انتشار برنگرداند: {ex.Message} نتیجه نامشخص است؛ پیش از تلاش دوباره Instagram را بررسی کنید.",
                ex.StatusCode,
                outcomeUnknown: true);
        }
    }

    private string PublicMediaUrl(Guid draftId, string fileName, string publicBaseUrl, string area = "publish") =>
        shareLinks.Create(currentUser.UserId!, area, Path.GetFileName(fileName),
            new Uri(publicBaseUrl.TrimEnd('/') + "/"));

    private async Task WaitForContainerAsync(
        string apiHost,
        string version,
        string containerId,
        string accessToken,
        CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + ContainerProcessingTimeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
            var url = $"{apiHost}/{version}/{Uri.EscapeDataString(containerId)}";
            using var document = await SendGraphApiAsync(HttpMethod.Get, url,
                new Dictionary<string, string> { ["fields"] = "status_code" }, accessToken, cancellationToken);
            var status = document.RootElement.TryGetProperty("status_code", out var statusNode) ? statusNode.GetString() : null;
            if (status == "FINISHED") return;
            if (status is "ERROR" or "EXPIRED")
                throw new InstagramPublishingException("Meta نتوانست یکی از عکس‌ها یا پست را آماده کند. فرمت و دسترسی عمومی عکس‌ها را بررسی کن.");
        }

        throw new InstagramPublishingException("Meta هنوز پست را آماده نکرده است. چند دقیقه بعد دوباره تلاش کن.", StatusCodes.Status504GatewayTimeout);
    }

    private async Task<JsonDocument> SendGraphApiAsync(
        HttpMethod method,
        string url,
        IReadOnlyDictionary<string, string> fields,
        string accessToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url);
        if (method == HttpMethod.Get)
        {
            var queryFields = fields.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            queryFields["access_token"] = accessToken;
            var query = string.Join('&', queryFields.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
            request.RequestUri = new Uri(string.IsNullOrEmpty(query) ? url : $"{url}?{query}");
        }
        else
        {
            var postFields = fields.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
            postFields["access_token"] = accessToken;
            request.Content = new FormUrlEncodedContent(postFields);
        }

        using var response = await httpClientFactory.CreateClient("instagram-publishing").SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await ReadResponseAsync(response, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Instagram Graph API returned HTTP {StatusCode}.", (int)response.StatusCode);
            string message = "درخواست به Instagram Graph API ناموفق بود.";
            try
            {
                using var error = JsonDocument.Parse(body);
                if (error.RootElement.TryGetProperty("error", out var errorObject)
                    && errorObject.TryGetProperty("message", out var messageNode)
                    && messageNode.ValueKind == JsonValueKind.String)
                    message = messageNode.GetString() ?? message;
            }
            catch (JsonException) { }

            var statusCode = response.StatusCode switch
            {
                HttpStatusCode.BadRequest => StatusCodes.Status400BadRequest,
                HttpStatusCode.Unauthorized => StatusCodes.Status401Unauthorized,
                HttpStatusCode.Forbidden => StatusCodes.Status403Forbidden,
                HttpStatusCode.TooManyRequests => StatusCodes.Status429TooManyRequests,
                >= HttpStatusCode.InternalServerError => StatusCodes.Status502BadGateway,
                _ => StatusCodes.Status502BadGateway
            };
            throw new InstagramPublishingException($"Meta API: {message}", statusCode);
        }

        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            throw new InstagramPublishingException("پاسخ Meta API قابل‌خواندن نبود.");
        }
    }

    private static string BuildCaption(InstagramCaptionPackage package, string language)
    {
        var caption = language switch
        {
            "fa" => package.Captions.Fa,
            "en" => package.Captions.En,
            _ => package.Captions.Ar
        };
        var callToAction = language switch
        {
            "fa" => package.CallsToAction.Fa,
            "en" => package.CallsToAction.En,
            _ => package.CallsToAction.Ar
        };
        var hashtags = package.Hashtags.TryGetValue(language, out var tags) ? string.Join(' ', tags) : string.Empty;
        return string.Join("\n\n", new[] { caption, callToAction, hashtags }.Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    private static byte[] EncodeInstagramJpeg(SKImage image)
    {
        for (var quality = 90; quality >= 60; quality -= 5)
        {
            using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, quality);
            if (encoded is not null && encoded.Size <= MaximumInstagramImageBytes)
                return encoded.ToArray();
        }

        throw new InstagramPublishingException("حجم JPEG این عکس پس از فشرده‌سازی هنوز از سقف ۸ مگابایت بیشتر است.", StatusCodes.Status400BadRequest);
    }

    private static string RequireId(JsonDocument document, string errorMessage)
    {
        if (document.RootElement.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
            return id.GetString()!;
        throw new InstagramPublishingException(errorMessage);
    }

    private async Task<string> ReadResponseAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        return body.Length > 256 * 1024 ? body[..(256 * 1024)] : body;
    }

    private static void TryDeleteDirectory(string path)
    {
        try { Directory.Delete(path, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
