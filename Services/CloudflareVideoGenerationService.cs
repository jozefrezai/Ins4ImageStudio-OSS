using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Ins4ImageStudio.Services;

public sealed partial class CloudflareVideoGenerationService(
    HttpClient cloudflareClient,
    IHttpClientFactory httpClientFactory,
    IOptions<CloudflareVideoOptions> options,
    IRuntimeAiSettingsService runtimeSettings,
    IConfiguration configuration,
    ILogger<CloudflareVideoGenerationService> logger) : IVideoGenerationService
{
    private const string DefaultModel = "xai/grok-imagine-video";
    private const int MaximumPromptLength = 2000;

    public async Task<GeneratedVideoData> GenerateAsync(
        string prompt,
        int durationSeconds,
        string resolution,
        string aspectRatio,
        GeneratedImageData? referenceImage,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var runtime = await runtimeSettings.GetAsync(cancellationToken);
        var accountId = FirstNonBlank(
            Environment.GetEnvironmentVariable("Cloudflare__AccountId"), runtime.CloudflareAccountId, settings.AccountId);
        var apiToken = FirstNonBlank(
            runtime.VideoApiKey,
            Environment.GetEnvironmentVariable("Cloudflare__ApiToken"), runtime.CloudflareApiToken, settings.ApiToken);
        if (string.IsNullOrWhiteSpace(accountId) || string.IsNullOrWhiteSpace(apiToken))
        {
            throw new VideoProviderException(
                StatusCodes.Status503ServiceUnavailable,
                "اتصال Cloudflare تنظیم نشده است. Account ID و API Token را در محیط برنامه وارد کنید.");
        }

        var model = string.IsNullOrWhiteSpace(runtime.VideoModel) ? DefaultModel : runtime.VideoModel;
        if (!VideoModelNameRegex().IsMatch(model) || model.Contains("..", StringComparison.Ordinal))
        {
            throw new VideoProviderException(StatusCodes.Status500InternalServerError, "شناسهٔ مدل ویدئو معتبر نیست.");
        }

        if (referenceImage is not null && model is not ("xai/grok-imagine-video" or "xai/grok-imagine-video-1.5-preview"))
        {
            throw new VideoProviderException(StatusCodes.Status400BadRequest,
                "مدل Cloudflare انتخاب‌شده تصویر مانکن را به‌عنوان مرجع نمی‌پذیرد. یکی از مدل‌های Grok Imagine Video را انتخاب کن.");
        }

        var baseUrl = FirstNonBlank(runtime.VideoBaseUrl, configuration["Cloudflare:BaseUrl"])
            ?? "https://api.cloudflare.com/client/v4";
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri($"{baseUrl.TrimEnd('/')}/accounts/{Uri.EscapeDataString(accountId)}/ai/run"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiToken);
        var input = new Dictionary<string, object>
        {
            ["prompt"] = prompt[..Math.Min(prompt.Length, MaximumPromptLength)],
            ["duration"] = durationSeconds,
            ["resolution"] = resolution,
            ["aspect_ratio"] = aspectRatio
        };
        if (referenceImage is not null)
        {
            var dataUri = $"data:{referenceImage.ContentType};base64,{Convert.ToBase64String(referenceImage.Bytes)}";
            input["image"] = new { url = dataUri };
        }

        request.Content = JsonContent.Create(new { model, input });

        using var response = await cloudflareClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Cloudflare video request failed with HTTP {StatusCode}.", (int)response.StatusCode);
            throw MapProviderError(response.StatusCode);
        }

        var maximumBytes = Math.Clamp(settings.MaxVideoMegabytes, 10, 500) * 1024L * 1024L;
        if (response.Content.Headers.ContentLength is long responseLength && responseLength > maximumBytes)
        {
            throw new VideoProviderException(StatusCodes.Status502BadGateway, "اندازهٔ ویدئوی دریافتی از حد مجاز بیشتر است.");
        }

        var responseBytes = await ReadBoundedAsync(response.Content, maximumBytes, cancellationToken);
        var contentType = response.Content.Headers.ContentType?.MediaType;
        if (contentType?.StartsWith("video/", StringComparison.OrdinalIgnoreCase) == true)
        {
            return ValidateVideo(responseBytes, maximumBytes);
        }

        try
        {
            using var document = JsonDocument.Parse(responseBytes);
            if (IsFailedResponse(document.RootElement))
            {
                throw new VideoProviderException(StatusCodes.Status502BadGateway, "سرویس Cloudflare نتوانست ویدئو را بسازد.");
            }

            var videoUrl = FindVideoUrl(document.RootElement);
            if (string.IsNullOrWhiteSpace(videoUrl))
            {
                throw new VideoProviderException(StatusCodes.Status502BadGateway, "پاسخ Cloudflare لینک ویدئو را نداشت.");
            }

            if (videoUrl.StartsWith("data:video/", StringComparison.OrdinalIgnoreCase))
            {
                var comma = videoUrl.IndexOf(',');
                if (comma < 0 || !videoUrl[..comma].Contains(";base64", StringComparison.OrdinalIgnoreCase))
                {
                    throw new VideoProviderException(StatusCodes.Status502BadGateway, "قالب ویدئوی دریافتی پشتیبانی نمی‌شود.");
                }

                var base64Video = videoUrl[(comma + 1)..];
                if (base64Video.Length > maximumBytes * 4 / 3 + 8)
                {
                    throw new VideoProviderException(StatusCodes.Status502BadGateway, "اندازهٔ ویدئوی دریافتی از حد مجاز بیشتر است.");
                }

                return ValidateVideo(Convert.FromBase64String(base64Video), maximumBytes);
            }

            if (!Uri.TryCreate(videoUrl, UriKind.Absolute, out var downloadUri))
            {
                throw new VideoProviderException(StatusCodes.Status502BadGateway, "لینک ویدئوی دریافتی معتبر نیست.");
            }

            return await DownloadVideoAsync(downloadUri, maximumBytes, cancellationToken);
        }
        catch (VideoProviderException)
        {
            throw;
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        {
            logger.LogWarning("Cloudflare returned an unrecognized video response.");
            throw new VideoProviderException(StatusCodes.Status502BadGateway, "پاسخ سرویس ویدئو قابل‌خواندن نبود.", ex);
        }
    }

    private async Task<GeneratedVideoData> DownloadVideoAsync(
        Uri uri,
        long maximumBytes,
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient("generated-video-download");
        var currentUri = uri;

        for (var redirectCount = 0; redirectCount <= 3; redirectCount++)
        {
            ValidateDownloadUri(currentUri);
            using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (IsRedirect(response.StatusCode))
            {
                if (redirectCount == 3 || response.Headers.Location is null)
                {
                    throw new VideoProviderException(StatusCodes.Status502BadGateway, "دریافت فایل ویدئو از سرویس ناموفق بود.");
                }

                currentUri = response.Headers.Location.IsAbsoluteUri
                    ? response.Headers.Location
                    : new Uri(currentUri, response.Headers.Location);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Cloudflare video file download failed with HTTP {StatusCode}.", (int)response.StatusCode);
                throw new VideoProviderException(StatusCodes.Status502BadGateway, "دریافت فایل ویدئو از سرویس ناموفق بود.");
            }

            if (response.Content.Headers.ContentLength is long contentLength && contentLength > maximumBytes)
            {
                throw new VideoProviderException(StatusCodes.Status502BadGateway, "اندازهٔ ویدئوی دریافتی از حد مجاز بیشتر است.");
            }

            var bytes = await ReadBoundedAsync(response.Content, maximumBytes, cancellationToken);
            return ValidateVideo(bytes, maximumBytes);
        }

        throw new VideoProviderException(StatusCodes.Status502BadGateway, "دریافت فایل ویدئو از سرویس ناموفق بود.");
    }

    private static GeneratedVideoData ValidateVideo(byte[] bytes, long maximumBytes)
    {
        if (bytes.Length < 12 || bytes.LongLength > maximumBytes
            || !bytes.AsSpan(4, 4).SequenceEqual("ftyp"u8))
        {
            throw new VideoProviderException(StatusCodes.Status502BadGateway, "فایل MP4 دریافتی نامعتبر است.");
        }

        return new GeneratedVideoData(bytes, "video/mp4", ".mp4");
    }

    private static async Task<byte[]> ReadBoundedAsync(
        HttpContent content,
        long maximumBytes,
        CancellationToken cancellationToken)
    {
        await using var input = await content.ReadAsStreamAsync(cancellationToken);
        using var output = new MemoryStream();
        var buffer = new byte[64 * 1024];
        while (true)
        {
            var read = await input.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                break;
            }

            if (output.Length + read > maximumBytes)
            {
                throw new VideoProviderException(StatusCodes.Status502BadGateway, "اندازهٔ ویدئوی دریافتی از حد مجاز بیشتر است.");
            }

            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        return output.ToArray();
    }

    private static bool IsFailedResponse(JsonElement root) =>
        (root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("success", out var success)
            && success.ValueKind == JsonValueKind.False)
        || (root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("state", out var state)
            && state.ValueKind == JsonValueKind.String
            && string.Equals(state.GetString(), "failed", StringComparison.OrdinalIgnoreCase));

    private static string? FindVideoUrl(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (root.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object
            && result.TryGetProperty("video", out var resultVideo))
        {
            return ReadVideoValue(resultVideo);
        }

        return root.TryGetProperty("video", out var video) ? ReadVideoValue(video) : null;
    }

    private static string? ReadVideoValue(JsonElement video) => video.ValueKind switch
    {
        JsonValueKind.String => video.GetString(),
        JsonValueKind.Object when video.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String => url.GetString(),
        _ => null
    };

    private static void ValidateDownloadUri(Uri uri)
    {
        var host = uri.Host;
        var allowedHost = host.Equals("aig.cloudflare.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".aig.cloudflare.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("r2.dev", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".r2.dev", StringComparison.OrdinalIgnoreCase)
            || host.Equals("cloudflarestream.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".cloudflarestream.com", StringComparison.OrdinalIgnoreCase);

        if (uri.Scheme != Uri.UriSchemeHttps || !allowedHost || !string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new VideoProviderException(StatusCodes.Status502BadGateway, "میزبان لینک فایل ویدئو مورد تأیید نیست.");
        }
    }

    private static bool IsRedirect(HttpStatusCode code) => code is
        HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
        or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    private static VideoProviderException MapProviderError(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new(
            StatusCodes.Status502BadGateway,
            "Cloudflare درخواست ویدئو را نپذیرفت. Account ID، API Token و دسترسی Workers AI را بررسی کنید."),
        HttpStatusCode.TooManyRequests => new(
            StatusCodes.Status429TooManyRequests,
            "محدودیت یا اعتبار Cloudflare اجازهٔ ساخت ویدئو نمی‌دهد. وضعیت حساب و صورتحساب را بررسی کنید."),
        HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => new(
            StatusCodes.Status504GatewayTimeout,
            "ساخت ویدئو بیش از زمان مجاز طول کشید."),
        _ when (int)statusCode >= 500 => new(
            StatusCodes.Status502BadGateway,
            "سرویس ساخت ویدئوی Cloudflare موقتاً در دسترس نیست."),
        _ => new(
            StatusCodes.Status502BadGateway,
            "Cloudflare درخواست ساخت ویدئو را قبول نکرد. تنظیمات ویدئو را بررسی کنید.")
    };

    [GeneratedRegex("^[A-Za-z0-9@._/-]+$")]
    private static partial Regex VideoModelNameRegex();

    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();
}
