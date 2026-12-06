using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ins4ImageStudio.Models;

namespace Ins4ImageStudio.Services;

public sealed class ConfigurableImageGenerationService(
    CloudflareImageGenerationService cloudflare,
    IHttpClientFactory httpClientFactory,
    IRuntimeAiSettingsService runtimeSettings,
    IConfiguration configuration,
    ILogger<ConfigurableImageGenerationService> logger) : IImageGenerationService
{
    private const long MaximumImageBytes = 30 * 1024 * 1024;

    public async Task<GeneratedImageData> GenerateAsync(
        string prompt,
        int width,
        int height,
        IReadOnlyList<GeneratedImageData> referenceImages,
        CancellationToken cancellationToken)
    {
        referenceImages ??= [];
        if (referenceImages.Count > 4)
        {
            throw new ImageProviderException(StatusCodes.Status400BadRequest,
                "برای هر تصویر حداکثر چهار عکس مرجع می‌توان فرستاد.");
        }

        var settings = await runtimeSettings.GetAsync(cancellationToken);
        if (referenceImages.Count > 0 && settings.ImageProvider is not ("Cloudflare" or "Google" or "OpenAI" or "Mock"))
        {
            throw new ImageProviderException(StatusCodes.Status400BadRequest,
                "ارائه‌دهندهٔ تصویر انتخاب‌شده عکس مرجع را نمی‌پذیرد. Google Image، OpenAI Images یا Cloudflare با مدل پشتیبانی‌شدهٔ FLUX.2 را انتخاب کن.");
        }

        return settings.ImageProvider switch
        {
            "Mock" => GenerateMockImage(),
            "Cloudflare" => await cloudflare.GenerateAsync(prompt, width, height, referenceImages, cancellationToken),
            "OpenAI" => await GenerateWithOpenAiAsync(settings, prompt, width, height, referenceImages, cancellationToken),
            "OpenAI-Compatible" => await GenerateWithOpenAiCompatibleAsync(settings, prompt, width, height, cancellationToken),
            "Google" => await GenerateWithGoogleAsync(settings, prompt, width, height, referenceImages, cancellationToken),
            _ => throw new ImageProviderException(StatusCodes.Status503ServiceUnavailable, "ارائه‌دهندهٔ تصویر پشتیبانی نمی‌شود.")
        };
    }

    private static GeneratedImageData GenerateMockImage()
    {
        // A valid transparent 1×1 PNG. Mock mode intentionally proves the workflow without
        // pretending to create AI imagery or sending prompts/references to an external service.
        var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLk6QAAAABJRU5ErkJggg==");
        return new GeneratedImageData(bytes, "image/png", ".png");
    }

    private async Task<GeneratedImageData> GenerateWithOpenAiAsync(
        RuntimeAiSettingsSnapshot settings,
        string prompt,
        int width,
        int height,
        IReadOnlyList<GeneratedImageData> referenceImages,
        CancellationToken cancellationToken)
    {
        var apiKey = FirstNonBlank(settings.ImageApiKey, settings.OpenAiApiKey, configuration["OpenAI:ApiKey"]);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ImageProviderException(StatusCodes.Status503ServiceUnavailable, "کلید API مربوط به OpenAI را در تنظیمات وارد کنید.");
        }

        var baseUrl = FirstNonBlank(settings.ImageBaseUrl, configuration["OpenAI:BaseUrl"])
            ?? "https://api.openai.com/v1";
        var endpoint = referenceImages.Count == 0 ? "images/generations" : "images/edits";
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"{baseUrl.TrimEnd('/')}/{endpoint}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        if (referenceImages.Count == 0)
        {
            request.Content = JsonContent.Create(new
            {
                model = settings.ImageModel,
                prompt,
                size = $"{width}x{height}",
                quality = "high",
                output_format = "png",
                n = 1
            });
        }
        else
        {
            var form = new MultipartFormDataContent();
            form.Add(new StringContent(settings.ImageModel), "model");
            form.Add(new StringContent(prompt), "prompt");
            form.Add(new StringContent($"{width}x{height}"), "size");
            form.Add(new StringContent("high"), "quality");
            form.Add(new StringContent("png"), "output_format");
            foreach (var referenceImage in referenceImages)
            {
                var referenceContent = new ByteArrayContent(referenceImage.Bytes);
                referenceContent.Headers.ContentType = new MediaTypeHeaderValue(referenceImage.ContentType);
                form.Add(referenceContent, "image[]", $"reference{referenceImage.Extension}");
            }
            request.Content = form;
        }

        using var response = await httpClientFactory.CreateClient("openai-compatible").SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        var body = await ReadBoundedAsync(response.Content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("OpenAI image request failed with HTTP {StatusCode}.", (int)response.StatusCode);
            throw MapImageProviderError(response.StatusCode, "OpenAI");
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("data", out var data)
                || data.ValueKind != JsonValueKind.Array
                || data.GetArrayLength() == 0
                || !data[0].TryGetProperty("b64_json", out var image)
                || image.ValueKind != JsonValueKind.String)
            {
                throw new ImageProviderException(StatusCodes.Status502BadGateway, "پاسخ OpenAI فایل تصویر را نداشت.");
            }

            return IdentifyImage(Convert.FromBase64String(image.GetString()!));
        }
        catch (ImageProviderException)
        {
            throw;
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        {
            throw new ImageProviderException(StatusCodes.Status502BadGateway, "پاسخ OpenAI قابل‌خواندن نبود.", ex);
        }
    }

    private async Task<GeneratedImageData> GenerateWithOpenAiCompatibleAsync(
        RuntimeAiSettingsSnapshot settings,
        string prompt,
        int width,
        int height,
        CancellationToken cancellationToken)
    {
        var baseUrl = settings.ImageBaseUrl;
        var apiKey = settings.ImageApiKey;
        if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ImageProviderException(StatusCodes.Status503ServiceUnavailable,
                "برای مدل سازگار با OpenAI، Base URL و کلید API را در بخش مدل تصویر وارد کنید.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"{baseUrl.TrimEnd('/')}/images/generations"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(new
        {
            model = settings.ImageModel,
            prompt,
            size = $"{width}x{height}",
            quality = "high",
            output_format = "png",
            n = 1
        });

        using var response = await httpClientFactory.CreateClient("openai-compatible").SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await ReadBoundedAsync(response.Content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("OpenAI-compatible image request failed with HTTP {StatusCode}.", (int)response.StatusCode);
            throw MapImageProviderError(response.StatusCode, "مدل سازگار با OpenAI");
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("data", out var data)
                || data.ValueKind != JsonValueKind.Array
                || data.GetArrayLength() == 0
                || !data[0].TryGetProperty("b64_json", out var image)
                || image.ValueKind != JsonValueKind.String)
            {
                throw new ImageProviderException(StatusCodes.Status502BadGateway, "پاسخ مدل سازگار با OpenAI فایل تصویر را نداشت.");
            }

            return IdentifyImage(Convert.FromBase64String(image.GetString()!));
        }
        catch (ImageProviderException)
        {
            throw;
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        {
            throw new ImageProviderException(StatusCodes.Status502BadGateway, "پاسخ مدل تصویر قابل‌خواندن نبود.", ex);
        }
    }

    private async Task<GeneratedImageData> GenerateWithGoogleAsync(
        RuntimeAiSettingsSnapshot settings,
        string prompt,
        int width,
        int height,
        IReadOnlyList<GeneratedImageData> referenceImages,
        CancellationToken cancellationToken)
    {
        var apiKey = FirstNonBlank(settings.ImageApiKey, settings.GoogleApiKey, configuration["Google:ApiKey"]);
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ImageProviderException(StatusCodes.Status503ServiceUnavailable, "کلید API مربوط به Google را در تنظیمات وارد کنید.");
        }

        var baseUrl = FirstNonBlank(settings.ImageBaseUrl, configuration["Google:BaseUrl"])
            ?? "https://generativelanguage.googleapis.com/v1beta";
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"{baseUrl.TrimEnd('/')}/interactions"));
        request.Headers.Add("x-goog-api-key", apiKey);
        object input = referenceImages.Count == 0
            ? prompt
            : new object[] { new { type = "text", text = prompt } }
                .Concat(referenceImages.Select(referenceImage => (object)new
                {
                    type = "image",
                    mime_type = referenceImage.ContentType,
                    data = Convert.ToBase64String(referenceImage.Bytes)
                }))
                .ToArray();

        request.Content = JsonContent.Create(new
        {
            model = settings.ImageModel,
            input,
            response_format = new
            {
                type = "image",
                aspect_ratio = GetInstagramAspectRatio(width, height),
                image_size = "2K"
            }
        });

        using var response = await httpClientFactory.CreateClient("openai-compatible").SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        var body = await ReadBoundedAsync(response.Content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Google image request failed with HTTP {StatusCode}.", (int)response.StatusCode);
            throw MapImageProviderError(response.StatusCode, "Google");
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            var imageData = FindMediaData(document.RootElement, "image");
            if (imageData is null)
            {
                throw new ImageProviderException(StatusCodes.Status502BadGateway, "پاسخ Google فایل تصویر را نداشت.");
            }

            return IdentifyImage(Convert.FromBase64String(imageData));
        }
        catch (ImageProviderException)
        {
            throw;
        }
        catch (Exception ex) when (ex is JsonException or FormatException)
        {
            throw new ImageProviderException(StatusCodes.Status502BadGateway, "پاسخ Google قابل‌خواندن نبود.", ex);
        }
    }

    internal static string? FindMediaData(JsonElement element, string mediaType)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty($"output_{mediaType}", out var output)
                && output.ValueKind == JsonValueKind.Object
                && output.TryGetProperty("data", out var outputData)
                && outputData.ValueKind == JsonValueKind.String)
            {
                return outputData.GetString();
            }

            if (element.TryGetProperty("type", out var type)
                && type.ValueKind == JsonValueKind.String
                && string.Equals(type.GetString(), mediaType, StringComparison.OrdinalIgnoreCase)
                && element.TryGetProperty("data", out var data)
                && data.ValueKind == JsonValueKind.String)
            {
                return data.GetString();
            }

            foreach (var property in element.EnumerateObject())
            {
                var found = FindMediaData(property.Value, mediaType);
                if (!string.IsNullOrWhiteSpace(found))
                {
                    return found;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var found = FindMediaData(item, mediaType);
                if (!string.IsNullOrWhiteSpace(found))
                {
                    return found;
                }
            }
        }

        return null;
    }

    internal static GeneratedImageData IdentifyImage(byte[] bytes)
    {
        if (bytes.Length < 12 || bytes.LongLength > MaximumImageBytes)
        {
            throw new ImageProviderException(StatusCodes.Status502BadGateway, "اندازهٔ فایل تصویر نامعتبر است.");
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

        throw new ImageProviderException(StatusCodes.Status502BadGateway, "قالب تصویر دریافتی پشتیبانی نمی‌شود.");
    }

    private static string GetInstagramAspectRatio(int width, int height)
    {
        var ratio = (double)width / height;
        if (Math.Abs(ratio - 0.8) < 0.025) return "4:5";
        if (Math.Abs(ratio - 9d / 16) < 0.025) return "9:16";
        if (Math.Abs(ratio - 1) < 0.025) return "1:1";
        return ratio > 1 ? "16:9" : "9:16";
    }

    private static async Task<byte[]> ReadBoundedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength is long length && length > MaximumImageBytes)
        {
            throw new ImageProviderException(StatusCodes.Status502BadGateway, "اندازهٔ تصویر دریافتی بیش از حد مجاز است.");
        }

        await using var source = await content.ReadAsStreamAsync(cancellationToken);
        using var target = new MemoryStream();
        var buffer = new byte[64 * 1024];
        while (true)
        {
            var read = await source.ReadAsync(buffer, cancellationToken);
            if (read == 0) break;
            if (target.Length + read > MaximumImageBytes)
            {
                throw new ImageProviderException(StatusCodes.Status502BadGateway, "اندازهٔ تصویر دریافتی بیش از حد مجاز است.");
            }

            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        return target.ToArray();
    }

    private static ImageProviderException MapImageProviderError(HttpStatusCode statusCode, string provider) => statusCode switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new(StatusCodes.Status502BadGateway,
            $"{provider} کلید API را نپذیرفت. کلید و دسترسی مدل را بررسی کنید."),
        HttpStatusCode.TooManyRequests => new(StatusCodes.Status429TooManyRequests,
            $"سهمیه یا محدودیت درخواست {provider} پر شده است."),
        _ when (int)statusCode >= 500 => new(StatusCodes.Status502BadGateway,
            $"سرویس تصویر {provider} موقتاً در دسترس نیست."),
        _ => new(StatusCodes.Status502BadGateway,
            $"{provider} درخواست ساخت تصویر را نپذیرفت؛ مدل و تنظیمات را بررسی کنید.")
    };

    private static string? FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();
}
