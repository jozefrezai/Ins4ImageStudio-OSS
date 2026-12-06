using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Ins4ImageStudio.Models;

namespace Ins4ImageStudio.Services;

public sealed record BufferChannel(string Id, string Name, string Service, bool Disconnected, bool Locked);
public sealed record BufferOrganization(string Id, string Name);

public sealed class BufferPublishingException(string message, int statusCode = 502, bool outcomeUnknown = false) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public bool OutcomeUnknown { get; } = outcomeUnknown;
}

public sealed class BufferPublishingService(
    IHttpClientFactory clients,
    IRuntimeAiSettingsService settings,
    IUserSocialConnectionsService socialConnections,
    ICurrentUser currentUser,
    IMediaShareLinks shareLinks,
    ILogger<BufferPublishingService> logger)
{
    private const string Endpoint = "https://api.buffer.com";

    public async Task<IReadOnlyList<BufferOrganization>> GetOrganizationsAsync(CancellationToken ct)
    {
        var token = await GetCurrentBufferTokenAsync(ct);
        var json = await QueryAsync("query { account { organizations { id name } } }", null, token, ct);
        return json.RootElement.GetProperty("data").GetProperty("account").GetProperty("organizations")
            .EnumerateArray().Select(x => new BufferOrganization(x.GetProperty("id").GetString()!, x.GetProperty("name").GetString() ?? "Buffer"))
            .ToArray();
    }

    public async Task<IReadOnlyList<BufferChannel>> GetInstagramChannelsAsync(string organizationId, CancellationToken ct)
    {
        var token = await GetCurrentBufferTokenAsync(ct);
        var json = await QueryAsync("query($org: OrganizationId!) { channels(input: { organizationId: $org }) { id name service isDisconnected isLocked } }",
            new { org = organizationId }, token, ct);
        return json.RootElement.GetProperty("data").GetProperty("channels").EnumerateArray()
            .Where(x => string.Equals(x.GetProperty("service").GetString(), "instagram", StringComparison.OrdinalIgnoreCase))
            .Select(x => new BufferChannel(x.GetProperty("id").GetString()!, x.GetProperty("name").GetString() ?? "Instagram",
                x.GetProperty("service").GetString() ?? "instagram", x.GetProperty("isDisconnected").GetBoolean(), x.GetProperty("isLocked").GetBoolean()))
            .ToArray();
    }

    public async Task<string> PublishAsync(InstagramPostDraft draft, string language, bool schedule, DateTime? dueAtUtc,
        IReadOnlyList<string> postTypes, string? videoFileName, bool reelShouldShareToFeed, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId) || draft.UserId != currentUser.UserId)
            throw new BufferPublishingException("The draft does not belong to the signed-in account.", 404);
        var connection = await socialConnections.GetForPublishingAsync(draft.UserId, "Buffer", ct);
        var cfg = await settings.GetAsync(ct);
        if (connection is null || string.IsNullOrWhiteSpace(connection.AccessToken)
            || string.IsNullOrWhiteSpace(connection.OrganizationId) || string.IsNullOrWhiteSpace(connection.ChannelId)
            || string.IsNullOrWhiteSpace(cfg.InstagramPublicBaseUrl))
            throw new BufferPublishingException("اتصال شخصی Buffer، کانال Instagram و نشانی عمومی HTTPS مدیر را کامل کنید.", 503);
        var channelList = await GetInstagramChannelsAsync(connection.OrganizationId, ct);
        var channel = channelList.SingleOrDefault(x => x.Id == connection.ChannelId);
        if (channel is null || channel.Disconnected || channel.Locked)
            throw new BufferPublishingException("کانال انتخاب‌شده در Buffer در دسترس نیست یا اتصال آن قطع شده است. کانال‌ها را دوباره بررسی کنید.", 409);

        var package = JsonSerializer.Deserialize<InstagramCaptionPackage>(draft.CaptionPackageJson, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var files = JsonSerializer.Deserialize<string[]>(draft.ImageFileNamesJson, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (package is null || files is not { Length: > 0 and <= 20 })
            throw new BufferPublishingException("Instagram posts must contain between 1 and 20 images.", 400);
        var captionText = language switch { "fa" => package.Captions.Fa, "en" => package.Captions.En, "ar" => package.Captions.Ar, _ => null };
        var cta = language switch { "fa" => package.CallsToAction.Fa, "en" => package.CallsToAction.En, "ar" => package.CallsToAction.Ar, _ => null };
        package.Hashtags.TryGetValue(language, out var tags);
        var caption = string.Join("\n\n", new[] { captionText, cta, tags is { Count: > 0 } ? string.Join(" ", tags) : null }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (string.IsNullOrWhiteSpace(caption)) throw new BufferPublishingException("کپشن انتخاب‌شده معتبر نیست.", 400);
        var mutation = "mutation($input: CreatePostInput!) { createPost(input: $input) { ... on PostActionSuccess { post { id } } ... on MutationError { message } } }";
        if (schedule && (dueAtUtc is null || dueAtUtc <= DateTime.UtcNow))
            throw new BufferPublishingException("برای زمان‌بندی، تاریخ آینده معتبری انتخاب کنید.", 400);
        if (postTypes.Contains("reel", StringComparer.Ordinal) && string.IsNullOrWhiteSpace(videoFileName))
            throw new BufferPublishingException("برای انتشار ریلز، فایل ویدئو انتخاب نشده است.", 400);

        var imageAssets = files.Select(file => (object)new { image = new { url = PublicMediaUrl("publish", file) } }).ToArray();
        var sent = new List<(string Type, string Id)>();
        foreach (var type in postTypes)
        {
            try
            {
                object[] assets = type == "reel"
                    ? [new { video = new { url = PublicMediaUrl("videos", videoFileName!) } }]
                    : type == "story"
                        ? [imageAssets[0]]
                        : imageAssets;
                using var response = await SendAsync(mutation, new
                {
                    input = new
                    {
                        channelId = connection.ChannelId,
                        text = caption,
                        assets,
                        metadata = new { instagram = new { type, shouldShareToFeed = type == "reel" ? reelShouldShareToFeed : type == "post" } },
                        schedulingType = "automatic",
                        mode = schedule ? "customScheduled" : "shareNow",
                        dueAt = schedule ? dueAtUtc!.Value.ToUniversalTime() : (DateTime?)null
                    }
                }, connection.AccessToken, ct, outcomeUnknownOnServerError: true);
                JsonDocument doc;
                try { doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken.None)); }
                catch (JsonException) { throw new BufferPublishingException("پاسخ Buffer پس از ارسال قابل خواندن نبود؛ وضعیت را در Buffer بررسی کنید و دوباره ارسال نکنید.", 502, true); }
                using (doc)
                {
                    if (doc.RootElement.TryGetProperty("errors", out var gqlErrors))
                    {
                        var code = response.StatusCode == HttpStatusCode.Unauthorized ? 401 : response.StatusCode == HttpStatusCode.Forbidden ? 403 : response.StatusCode == (HttpStatusCode)429 ? 429 : 502;
                        if (code == 401 && currentUser.UserId is { } userId)
                            await socialConnections.MarkReauthenticationRequiredAsync(userId, "Buffer", ct);
                        var apiErrorMessage = code == 401 ? "کلید Buffer نامعتبر یا لغوشده است. تنظیمات را بررسی و اتصال را دوباره تست کنید." : code == 403 ? "کلید Buffer به کانال انتخاب‌شده دسترسی ندارد. دسترسی کانال را بررسی کنید." : code == 429 ? "محدودیت درخواست Buffer اعمال شده است. چند دقیقه صبر کنید و دوباره تلاش کنید." : ExtractError(gqlErrors);
                        throw new BufferPublishingException(apiErrorMessage, code);
                    }
                    var result = doc.RootElement.GetProperty("data").GetProperty("createPost");
                    if (result.TryGetProperty("message", out var message)) throw new BufferPublishingException(message.GetString() ?? "خطای Buffer API", 422);
                    var postId = result.GetProperty("post").GetProperty("id").GetString();
                    if (string.IsNullOrWhiteSpace(postId)) throw new BufferPublishingException("Buffer پست را نپذیرفت یا شناسه پست برنگرداند.");
                    sent.Add((type, postId));
                    logger.LogInformation("Instagram draft {DraftId} accepted by Buffer as {PostType} {PostId}.", draft.Id, type, postId);
                }
            }
            catch (BufferPublishingException ex) when (sent.Count > 0)
            {
                var completed = string.Join(", ", sent.Select(item => $"{item.Type}:{item.Id}"));
                throw new BufferPublishingException($"بخشی از قالب‌ها در Buffer ثبت شد ({completed})، اما {type} کامل نشد: {ex.Message} برای جلوگیری از ارسال تکراری، دوباره نزن و وضعیت Buffer را بررسی کن.", ex.StatusCode, true);
            }
        }
        var resultId = "buffer:" + string.Join(",", sent.Select(item => item.Id));
        // RuntimeAiSettings stores this summary in an nvarchar(120) column. Keep all
        // normal Buffer IDs when they fit, otherwise retain the first ID; all IDs
        // remain in the structured log above.
        return resultId.Length <= 120 ? resultId : "buffer:" + sent[0].Id;

        string PublicMediaUrl(string area, string fileName) => shareLinks.Create(draft.UserId, area, fileName, new Uri(cfg.InstagramPublicBaseUrl!.TrimEnd('/') + "/"));
    }

    private async Task<JsonDocument> QueryAsync(string query, object? variables, string accessToken, CancellationToken ct)
    {
        using var response = await SendAsync(query, variables, accessToken, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        JsonDocument json;
        try { json = JsonDocument.Parse(body); }
        catch (JsonException) { throw new BufferPublishingException("پاسخ Buffer قابل خواندن نیست."); }
        if (!response.IsSuccessStatusCode || json.RootElement.TryGetProperty("errors", out var errors))
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                json.Dispose();
                if (currentUser.UserId is { } userId) await socialConnections.MarkReauthenticationRequiredAsync(userId, "Buffer", ct);
                throw new BufferPublishingException("کلید Buffer نامعتبر یا لغوشده است. کلید را در تنظیمات بررسی و اتصال را دوباره تست کنید.", 401);
            }
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                json.Dispose();
                throw new BufferPublishingException("کلید Buffer اجازه دسترسی به سازمان یا کانال انتخاب‌شده را ندارد. دسترسی حساب و کانال را بررسی کنید.", 403);
            }
            if (response.StatusCode == (HttpStatusCode)429)
            {
                json.Dispose();
                throw new BufferPublishingException("محدودیت درخواست Buffer اعمال شده است. چند دقیقه صبر کنید و دوباره تلاش کنید.", 429);
            }
            var status = response.StatusCode == HttpStatusCode.Unauthorized ? 401 : response.StatusCode == (HttpStatusCode)429 ? 429 : 502;
            var message = json.RootElement.TryGetProperty("errors", out errors) ? ExtractError(errors) : "درخواست به Buffer ناموفق بود.";
            json.Dispose();
            throw new BufferPublishingException(message, status);
        }
        return json;
    }

    private async Task<HttpResponseMessage> SendAsync(string query, object? variables, string accessToken, CancellationToken ct, bool outcomeUnknownOnServerError = false)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        req.Content = new StringContent(JsonSerializer.Serialize(new { query, variables }), Encoding.UTF8, "application/json");
        try
        {
            var response = await clients.CreateClient("buffer").SendAsync(req, ct);
            if (outcomeUnknownOnServerError && (int)response.StatusCode >= 500) { response.Dispose(); throw new BufferPublishingException("پاسخ قطعی از Buffer دریافت نشد. برای جلوگیری از پست تکراری، پیش از تلاش دوباره صف Buffer را بررسی کنید.", 502, true); }
            if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.Unauthorized && (int)response.StatusCode != 429)
                logger.LogWarning("Buffer API returned HTTP {StatusCode}.", (int)response.StatusCode);
            return response;
        }
        catch (HttpRequestException ex) { logger.LogWarning(ex, "Buffer API network request failed."); throw new BufferPublishingException("ارتباط با Buffer قطع شد و نتیجه انتشار نامشخص است. پیش از تلاش دوباره، Buffer را برای جلوگیری از پست تکراری بررسی کنید.", 502, outcomeUnknownOnServerError); }
        catch (OperationCanceledException) when (outcomeUnknownOnServerError)
        {
            throw new BufferPublishingException("درخواست Buffer timeout شد و نتیجه انتشار نامشخص است. پیش از تلاش دوباره، Buffer را برای جلوگیری از پست تکراری بررسی کنید.", 504, true);
        }
        catch (OperationCanceledException)
        {
            throw new BufferPublishingException("درخواست بررسی اتصال به Buffer بیش از زمان مجاز طول کشید. شبکه را بررسی و دوباره تست کنید.", 504);
        }
    }

    private async Task<string> GetCurrentBufferTokenAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId)) throw new BufferPublishingException("برای اتصال Buffer وارد حساب شوید.", 401);
        var connection = await socialConnections.GetForPublishingAsync(currentUser.UserId, "Buffer", ct);
        if (connection is null || string.IsNullOrWhiteSpace(connection.AccessToken))
            throw new BufferPublishingException("ابتدا حساب Buffer خودتان را در تنظیمات اتصال دهید.", 503);
        return connection.AccessToken;
    }

    private static string ExtractError(JsonElement errors) => errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0
        ? errors[0].TryGetProperty("message", out var m) ? m.GetString() ?? "خطای Buffer API" : "خطای Buffer API"
        : "درخواست به Buffer ناموفق بود.";
}
