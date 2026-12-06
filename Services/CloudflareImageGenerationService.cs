using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace Ins4ImageStudio.Services;

public sealed partial class CloudflareImageGenerationService(
    HttpClient httpClient,
    IOptions<CloudflareImageOptions> options,
    IRuntimeAiSettingsService runtimeSettings,
    IConfiguration configuration,
    ILogger<CloudflareImageGenerationService> logger) : IImageGenerationService
{
    private const string DefaultModel = "@cf/black-forest-labs/flux-2-klein-4b";

    public async Task<GeneratedImageData> GenerateAsync(
        string prompt,
        int width,
        int height,
        IReadOnlyList<GeneratedImageData> referenceImages,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var runtime = await runtimeSettings.GetAsync(cancellationToken);
        var accountId = FirstNonBlank(
            Environment.GetEnvironmentVariable("Cloudflare__AccountId"), runtime.CloudflareAccountId, settings.AccountId);
        var apiToken = FirstNonBlank(
            runtime.ImageApiKey,
            Environment.GetEnvironmentVariable("Cloudflare__ApiToken"), runtime.CloudflareApiToken, settings.ApiToken);
        if (string.IsNullOrWhiteSpace(accountId) || string.IsNullOrWhiteSpace(apiToken))
        {
            throw new ImageProviderException(
                StatusCodes.Status503ServiceUnavailable,
                "اتصال تولید تصویر تنظیم نشده است. Account ID و API Token را در متغیرهای محیطی وارد کنید.");
        }

        var model = string.IsNullOrWhiteSpace(runtime.ImageModel) ? DefaultModel : runtime.ImageModel;
        if (!ModelNameRegex().IsMatch(model) || model.Contains("..", StringComparison.Ordinal))
        {
            throw new ImageProviderException(StatusCodes.Status500InternalServerError, "شناسه‌ی مدل تصویر معتبر نیست.");
        }

        if (referenceImages.Count > 0
            && model is not ("@cf/black-forest-labs/flux-2-klein-4b" or "@cf/black-forest-labs/flux-2-klein-9b" or "@cf/black-forest-labs/flux-2-dev"))
        {
            throw new ImageProviderException(StatusCodes.Status400BadRequest,
                "مدل Cloudflare انتخاب‌شده عکس مرجع را نمی‌پذیرد. برای استفاده از مرجع مدل و لوکیشن، یکی از مدل‌های FLUX.2 را در تنظیمات تصویر انتخاب کن.");
        }

        var baseUrl = FirstNonBlank(runtime.ImageBaseUrl, configuration["Cloudflare:BaseUrl"])
            ?? "https://api.cloudflare.com/client/v4";
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri($"{baseUrl.TrimEnd('/')}/accounts/{Uri.EscapeDataString(accountId)}/ai/run/{model}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiToken);

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(prompt), "prompt");
        form.Add(new StringContent(width.ToString(System.Globalization.CultureInfo.InvariantCulture)), "width");
        form.Add(new StringContent(height.ToString(System.Globalization.CultureInfo.InvariantCulture)), "height");
        for (var index = 0; index < referenceImages.Count; index++)
        {
            var referenceBytes = ResizeReferenceForFlux(referenceImages[index].Bytes);
            var imageContent = new ByteArrayContent(referenceBytes);
            imageContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(imageContent, $"input_image_{index}", $"reference-{index}.png");
        }
        request.Content = form;

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Cloudflare image request failed with HTTP {StatusCode}.", (int)response.StatusCode);
            throw MapProviderError(response.StatusCode);
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.MediaType;
        if (contentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true)
        {
            return IdentifyImage(bytes);
        }

        try
        {
            using var document = JsonDocument.Parse(bytes);
            var base64 = FindBase64Image(document.RootElement);
            if (string.IsNullOrWhiteSpace(base64))
            {
                throw new ImageProviderException(
                    StatusCodes.Status502BadGateway,
                    "پاسخ سرویس تصویر شامل فایل تصویر نبود.");
            }

            var comma = base64.IndexOf(',');
            if (base64.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) && comma >= 0)
            {
                base64 = base64[(comma + 1)..];
            }

            return IdentifyImage(Convert.FromBase64String(base64));
        }
        catch (ImageProviderException)
        {
            throw;
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        {
            logger.LogWarning("Cloudflare returned an unrecognized image response.");
            throw new ImageProviderException(
                StatusCodes.Status502BadGateway,
                "پاسخ سرویس تصویر قابل‌خواندن نبود.",
                ex);
        }
    }

    private static byte[] ResizeReferenceForFlux(byte[] bytes)
    {
        using var source = SKBitmap.Decode(bytes);
        if (source is null || source.Width <= 0 || source.Height <= 0)
            throw new ImageProviderException(StatusCodes.Status400BadRequest, "فایل عکس مانکن قابل‌خواندن نیست.");

        const int maximumDimension = 511;
        var scale = Math.Min(1d, Math.Min((double)maximumDimension / source.Width, (double)maximumDimension / source.Height));
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        using var resized = source.Resize(
            new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        if (resized is null)
            throw new ImageProviderException(StatusCodes.Status400BadRequest, "تغییر اندازهٔ عکس مانکن برای مدل تصویر ناموفق بود.");

        using var image = SKImage.FromBitmap(resized);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        if (encoded is null)
            throw new ImageProviderException(StatusCodes.Status400BadRequest, "آماده‌سازی تصویر مانکن برای مدل تصویر ناموفق بود.");
        return encoded.ToArray();
    }

    private static string? FindBase64Image(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("success", out var success)
            && success.ValueKind == JsonValueKind.False)
        {
            return null;
        }

        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("result", out var result))
        {
            if (result.ValueKind == JsonValueKind.Object && result.TryGetProperty("image", out var image)
                && image.ValueKind == JsonValueKind.String)
            {
                return image.GetString();
            }

            if (result.ValueKind == JsonValueKind.String)
            {
                return result.GetString();
            }
        }

        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("image", out var rootImage)
            && rootImage.ValueKind == JsonValueKind.String)
        {
            return rootImage.GetString();
        }

        return null;
    }

    private static GeneratedImageData IdentifyImage(byte[] bytes)
    {
        if (bytes.Length < 12 || bytes.Length > 30 * 1024 * 1024)
        {
            throw new ImageProviderException(StatusCodes.Status502BadGateway, "اندازه‌ی فایل تصویر نامعتبر است.");
        }

        if (bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            return new GeneratedImageData(bytes, "image/png", ".png");
        }

        if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return new GeneratedImageData(bytes, "image/jpeg", ".jpg");
        }

        if (bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8))
        {
            return new GeneratedImageData(bytes, "image/webp", ".webp");
        }

        throw new ImageProviderException(StatusCodes.Status502BadGateway, "فرمت فایل دریافتی تصویر پشتیبانی نمی‌شود.");
    }

    private static ImageProviderException MapProviderError(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new(
            StatusCodes.Status502BadGateway,
            "Cloudflare درخواست را نپذیرفت. API Token، دسترسی Workers AI و Account ID را بررسی کنید."),
        HttpStatusCode.TooManyRequests => new(
            StatusCodes.Status429TooManyRequests,
            "سهمیه یا محدودیت درخواست Cloudflare پر شده است. بعداً دوباره تلاش کنید."),
        HttpStatusCode.RequestTimeout or HttpStatusCode.GatewayTimeout => new(
            StatusCodes.Status504GatewayTimeout,
            "زمان پاسخ سرویس تولید تصویر تمام شد."),
        _ when (int)statusCode >= 500 => new(
            StatusCodes.Status502BadGateway,
            "سرویس تولید تصویر موقتاً در دسترس نیست."),
        _ => new(
            StatusCodes.Status502BadGateway,
            "Cloudflare درخواست تصویر را قبول نکرد. تنظیمات درخواست را بررسی کنید.")
    };

    [GeneratedRegex("^@cf/[A-Za-z0-9._/-]+$")]
    private static partial Regex ModelNameRegex();

    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();
}
