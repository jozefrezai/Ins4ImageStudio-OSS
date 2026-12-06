using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ins4ImageStudio.Models;

namespace Ins4ImageStudio.Services;

public sealed class ConfigurableVideoGenerationService(
    CloudflareVideoGenerationService cloudflare,
    IHttpClientFactory httpClientFactory,
    IRuntimeAiSettingsService runtimeSettings,
    IConfiguration configuration,
    ILogger<ConfigurableVideoGenerationService> logger) : IVideoGenerationService
{
    private const long MaximumVideoBytes = 150 * 1024 * 1024;

    public async Task<GeneratedVideoData> GenerateAsync(
        string prompt,
        int durationSeconds,
        string resolution,
        string aspectRatio,
        GeneratedImageData? referenceImage,
        CancellationToken cancellationToken)
    {
        var settings = await runtimeSettings.GetAsync(cancellationToken);
        if (settings.VideoProvider == "Cloudflare")
        {
            if (resolution is not ("480p" or "720p"))
            {
                throw new VideoProviderException(StatusCodes.Status400BadRequest,
                    "Cloudflare از خروجی 480p یا 720p پشتیبانی می‌کند.");
            }

            return await cloudflare.GenerateAsync(prompt, durationSeconds, resolution, aspectRatio, referenceImage, cancellationToken);
        }

        if (settings.VideoProvider == "Google")
        {
            if (resolution is not ("360p" or "720p" or "1080p" or "4k"))
            {
                throw new VideoProviderException(StatusCodes.Status400BadRequest,
                    "کیفیت انتخاب‌شده برای Google پشتیبانی نمی‌شود.");
            }

            return await GenerateWithGoogleAsync(settings, prompt, durationSeconds, resolution, aspectRatio, referenceImage, cancellationToken);
        }

        throw new VideoProviderException(StatusCodes.Status503ServiceUnavailable, "ارائه‌دهندهٔ ویدئو پشتیبانی نمی‌شود.");
    }

    private async Task<GeneratedVideoData> GenerateWithGoogleAsync(
        RuntimeAiSettingsSnapshot settings,
        string prompt,
        int durationSeconds,
        string resolution,
        string aspectRatio,
        GeneratedImageData? referenceImage,
        CancellationToken cancellationToken)
    {
        var apiKey = FirstNonBlank(settings.VideoApiKey, settings.GoogleApiKey, configuration["Google:ApiKey"]);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new VideoProviderException(StatusCodes.Status503ServiceUnavailable, "کلید API مربوط به Google را در تنظیمات وارد کنید.");
        }

        var baseUrl = FirstNonBlank(settings.VideoBaseUrl, configuration["Google:BaseUrl"])
            ?? "https://generativelanguage.googleapis.com/v1beta";
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"{baseUrl.TrimEnd('/')}/interactions"));
        request.Headers.Add("x-goog-api-key", apiKey);
        object input = referenceImage is null
            ? $"{prompt}\n\nTarget video duration: approximately {durationSeconds} seconds."
            : new object[]
            {
                new
                {
                    type = "image",
                    mime_type = referenceImage.ContentType,
                    data = Convert.ToBase64String(referenceImage.Bytes)
                },
                new
                {
                    type = "text",
                    text = $"{prompt}\n\nTarget video duration: approximately {durationSeconds} seconds."
                }
            };

        request.Content = JsonContent.Create(new
        {
            model = settings.VideoModel,
            input,
            response_format = new
            {
                type = "video",
                aspect_ratio = aspectRatio,
                resolution
            }
        });

        using var response = await httpClientFactory.CreateClient("openai-compatible").SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        var responseBody = await ReadBoundedAsync(response.Content, MaximumVideoBytes, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Google video request failed with HTTP {StatusCode}.", (int)response.StatusCode);
            throw MapVideoProviderError(response.StatusCode, "Google");
        }

        try
        {
            using var document = JsonDocument.Parse(responseBody);
            var videoData = ConfigurableImageGenerationService.FindMediaData(document.RootElement, "video");
            if (!string.IsNullOrWhiteSpace(videoData))
            {
                return ValidateVideo(Convert.FromBase64String(videoData));
            }

            var uri = FindVideoUri(document.RootElement);
            if (uri is null)
            {
                throw new VideoProviderException(StatusCodes.Status502BadGateway, "پاسخ Google لینک یا فایل فیلم را نداشت.");
            }

            return await PollAndDownloadGoogleVideoAsync(uri, apiKey, cancellationToken);
        }
        catch (VideoProviderException)
        {
            throw;
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        {
            throw new VideoProviderException(StatusCodes.Status502BadGateway, "پاسخ Google قابل‌خواندن نبود.", ex);
        }
    }

    private async Task<GeneratedVideoData> PollAndDownloadGoogleVideoAsync(
        Uri videoUri,
        string apiKey,
        CancellationToken cancellationToken)
    {
        if (!IsGoogleHost(videoUri.Host) || videoUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new VideoProviderException(StatusCodes.Status502BadGateway, "میزبان فایل فیلم Google معتبر نیست.");
        }

        var fileIdMatch = Regex.Match(videoUri.AbsolutePath, @"/files/(?<id>[A-Za-z0-9_-]+)");
        if (!fileIdMatch.Success)
        {
            throw new VideoProviderException(StatusCodes.Status502BadGateway, "شناسهٔ فایل فیلم Google معتبر نیست.");
        }

        var fileId = fileIdMatch.Groups["id"].Value;
        var googleClient = httpClientFactory.CreateClient("google-ai");
        var active = false;

        for (var attempt = 0; attempt < 120; attempt++)
        {
            using var statusRequest = new HttpRequestMessage(HttpMethod.Get, $"files/{Uri.EscapeDataString(fileId)}");
            statusRequest.Headers.Add("x-goog-api-key", apiKey);
            using var statusResponse = await googleClient.SendAsync(
                statusRequest,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (!statusResponse.IsSuccessStatusCode)
            {
                throw MapVideoProviderError(statusResponse.StatusCode, "Google");
            }

            using var statusJson = await JsonDocument.ParseAsync(
                await statusResponse.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            var state = statusJson.RootElement.TryGetProperty("state", out var stateElement)
                ? stateElement.GetString()
                : null;
            if (string.Equals(state, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            {
                active = true;
                break;
            }

            if (string.Equals(state, "FAILED", StringComparison.OrdinalIgnoreCase))
            {
                throw new VideoProviderException(StatusCodes.Status502BadGateway, "Google نتوانست فایل فیلم را آماده کند.");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
        }

        if (!active)
        {
            throw new VideoProviderException(StatusCodes.Status504GatewayTimeout, "آماده‌سازی فایل فیلم در Google بیش از زمان مجاز طول کشید.");
        }

        return await DownloadGoogleVideoAsync(videoUri, apiKey, cancellationToken);
    }

    private async Task<GeneratedVideoData> DownloadGoogleVideoAsync(
        Uri uri,
        string apiKey,
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient("google-video-download");
        var currentUri = uri;

        for (var redirectCount = 0; redirectCount <= 3; redirectCount++)
        {
            if (currentUri.Scheme != Uri.UriSchemeHttps || !IsGoogleHost(currentUri.Host))
            {
                throw new VideoProviderException(StatusCodes.Status502BadGateway, "لینک دانلود فیلم Google مورد تأیید نیست.");
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
            if (currentUri.Host.Equals("generativelanguage.googleapis.com", StringComparison.OrdinalIgnoreCase))
            {
                request.Headers.Add("x-goog-api-key", apiKey);
            }

            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (IsRedirect(response.StatusCode))
            {
                if (redirectCount == 3 || response.Headers.Location is null)
                {
                    throw new VideoProviderException(StatusCodes.Status502BadGateway, "دانلود فایل فیلم Google ناموفق بود.");
                }

                currentUri = response.Headers.Location.IsAbsoluteUri
                    ? response.Headers.Location
                    : new Uri(currentUri, response.Headers.Location);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw MapVideoProviderError(response.StatusCode, "Google");
            }

            return ValidateVideo(await ReadBoundedAsync(response.Content, MaximumVideoBytes, cancellationToken));
        }

        throw new VideoProviderException(StatusCodes.Status502BadGateway, "دانلود فایل فیلم Google ناموفق بود.");
    }

    private static Uri? FindVideoUri(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("output_video", out var output)
                && output.ValueKind == JsonValueKind.Object
                && output.TryGetProperty("uri", out var outputUri)
                && outputUri.ValueKind == JsonValueKind.String
                && Uri.TryCreate(outputUri.GetString(), UriKind.Absolute, out var parsedOutputUri))
            {
                return parsedOutputUri;
            }

            if (root.TryGetProperty("type", out var type)
                && type.ValueKind == JsonValueKind.String
                && string.Equals(type.GetString(), "video", StringComparison.OrdinalIgnoreCase)
                && root.TryGetProperty("uri", out var uri)
                && uri.ValueKind == JsonValueKind.String
                && Uri.TryCreate(uri.GetString(), UriKind.Absolute, out var parsedUri))
            {
                return parsedUri;
            }

            foreach (var property in root.EnumerateObject())
            {
                var found = FindVideoUri(property.Value);
                if (found is not null) return found;
            }
        }
        else if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray())
            {
                var found = FindVideoUri(item);
                if (found is not null) return found;
            }
        }

        return null;
    }

    private static async Task<byte[]> ReadBoundedAsync(
        HttpContent content,
        long maximumBytes,
        CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength is long length && length > maximumBytes)
        {
            throw new VideoProviderException(StatusCodes.Status502BadGateway, "اندازهٔ فیلم دریافتی از حد مجاز بیشتر است.");
        }

        await using var input = await content.ReadAsStreamAsync(cancellationToken);
        using var output = new MemoryStream();
        var buffer = new byte[64 * 1024];
        while (true)
        {
            var read = await input.ReadAsync(buffer, cancellationToken);
            if (read == 0) break;
            if (output.Length + read > maximumBytes)
            {
                throw new VideoProviderException(StatusCodes.Status502BadGateway, "اندازهٔ فیلم دریافتی از حد مجاز بیشتر است.");
            }

            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        return output.ToArray();
    }

    private static GeneratedVideoData ValidateVideo(byte[] bytes)
    {
        if (bytes.Length < 12 || bytes.LongLength > MaximumVideoBytes
            || !bytes.AsSpan(4, 4).SequenceEqual("ftyp"u8))
        {
            throw new VideoProviderException(StatusCodes.Status502BadGateway, "فایل MP4 دریافتی نامعتبر است.");
        }

        return new GeneratedVideoData(bytes, "video/mp4", ".mp4");
    }

    private static VideoProviderException MapVideoProviderError(HttpStatusCode statusCode, string provider) => statusCode switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new(StatusCodes.Status502BadGateway,
            $"{provider} کلید API را نپذیرفت. کلید و دسترسی مدل را بررسی کنید."),
        HttpStatusCode.TooManyRequests => new(StatusCodes.Status429TooManyRequests,
            $"سهمیه یا محدودیت درخواست {provider} پر شده است."),
        _ when (int)statusCode >= 500 => new(StatusCodes.Status502BadGateway,
            $"سرویس فیلم {provider} موقتاً در دسترس نیست."),
        _ => new(StatusCodes.Status502BadGateway,
            $"{provider} درخواست ساخت فیلم را نپذیرفت؛ مدل و تنظیمات را بررسی کنید.")
    };

    private static bool IsGoogleHost(string host) =>
        host.Equals("generativelanguage.googleapis.com", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".googleapis.com", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".googleusercontent.com", StringComparison.OrdinalIgnoreCase);

    private static bool IsRedirect(HttpStatusCode code) => code is
        HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
        or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();
}
