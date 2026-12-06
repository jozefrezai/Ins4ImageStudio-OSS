using System.Security.Cryptography;
using System.Data;
using Ins4ImageStudio.Data;
using Ins4ImageStudio.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Ins4ImageStudio.Services;

public sealed record RuntimeAiSettingsSnapshot(
    string ImageProvider,
    string ImageModel,
    string VideoProvider,
    string VideoModel,
    string PromptProvider,
    string PromptModel,
    string? PromptBaseUrl,
    string? PromptApiKey,
    string? ImageBaseUrl,
    string? ImageApiKey,
    string? VideoBaseUrl,
    string? VideoApiKey,
    string? CloudflareAccountId,
    string? CloudflareApiToken,
    string? OpenAiApiKey,
    string? GoogleApiKey,
    string InstagramLoginType,
    string? InstagramUserId,
    string InstagramApiVersion,
    string? InstagramPublicBaseUrl,
    string? InstagramAccessToken,
    string InstagramProvider,
    string? BufferApiKey,
    string? BufferOrganizationId,
    string? BufferChannelId,
    string? BufferChannelName,
    int DailyPromptLimitPerUser,
    int DailyImageLimitPerUser,
    int DailyVideoLimitPerUser,
    int DailyCaptionLimitPerUser,
    int MaxConcurrentOperationsPerUser,
    int MaxConcurrentOperationsGlobal,
    string? BufferOAuthClientId,
    string? BufferOAuthClientSecret,
    string? MetaOAuthAppId,
    string? MetaOAuthAppSecret);

public sealed record RuntimeAiSettingsUpdate(
    string ImageProvider,
    string ImageModel,
    string VideoProvider,
    string VideoModel,
    string PromptProvider,
    string PromptModel,
    string? PromptBaseUrl,
    string? PromptApiKey,
    bool ClearPromptApiKey,
    string? ImageBaseUrl,
    string? ImageApiKey,
    bool ClearImageApiKey,
    string? VideoBaseUrl,
    string? VideoApiKey,
    bool ClearVideoApiKey,
    string? CloudflareAccountId,
    string? CloudflareApiToken,
    bool ClearCloudflareApiToken,
    string? OpenAiApiKey,
    bool ClearOpenAiApiKey,
    string? GoogleApiKey,
    bool ClearGoogleApiKey,
    string InstagramLoginType,
    string? InstagramUserId,
    string InstagramApiVersion,
    string? InstagramPublicBaseUrl,
    string? InstagramAccessToken,
    bool ClearInstagramAccessToken,
    string InstagramProvider,
    string? BufferApiKey,
    bool ClearBufferApiKey,
    string? BufferOrganizationId,
    string? BufferChannelId,
    string? BufferChannelName,
    int DailyPromptLimitPerUser,
    int DailyImageLimitPerUser,
    int DailyVideoLimitPerUser,
    int DailyCaptionLimitPerUser,
    int MaxConcurrentOperationsPerUser,
    int MaxConcurrentOperationsGlobal);

public sealed record AdminRuntimeSettingsUpdate(
    string ImageProvider, string ImageModel, string? ImageBaseUrl, string? ImageApiKey, bool ClearImageApiKey,
    string VideoProvider, string VideoModel, string? VideoBaseUrl, string? VideoApiKey, bool ClearVideoApiKey,
    string PromptProvider, string PromptModel, string? PromptBaseUrl, string? PromptApiKey, bool ClearPromptApiKey,
    string? CloudflareAccountId, string? CloudflareApiToken, bool ClearCloudflareApiToken,
    string? OpenAiApiKey, bool ClearOpenAiApiKey, string? GoogleApiKey, bool ClearGoogleApiKey,
    string? InstagramPublicBaseUrl, int DailyPromptLimitPerUser, int DailyImageLimitPerUser,
    int DailyVideoLimitPerUser, int DailyCaptionLimitPerUser, int MaxConcurrentOperationsPerUser,
    int MaxConcurrentOperationsGlobal, string? BufferOAuthClientId, string? BufferOAuthClientSecret,
    bool ClearBufferOAuthClientSecret, string? MetaOAuthAppId, string? MetaOAuthAppSecret,
    bool ClearMetaOAuthAppSecret);

public interface IRuntimeAiSettingsService
{
    Task<RuntimeAiSettingsSnapshot> GetAsync(CancellationToken cancellationToken);
    Task SaveAsync(RuntimeAiSettingsUpdate update, CancellationToken cancellationToken);
    Task SaveAdminAsync(AdminRuntimeSettingsUpdate update, CancellationToken cancellationToken);
}

public sealed class RuntimeAiSettingsService : IRuntimeAiSettingsService
{
    private static readonly HashSet<string> Providers = new(StringComparer.Ordinal)
    {
        "Cloudflare", "OpenAI", "Google", "Mock"
    };

    private readonly ImageStudioDbContext _db;
    private readonly IDataProtector _protector;

    public RuntimeAiSettingsService(ImageStudioDbContext db, IDataProtectionProvider protectionProvider)
    {
        _db = db;
        _protector = protectionProvider.CreateProtector("Ins4ImageStudio.RuntimeAiSettings.Secrets.v1");
    }

    public async Task<RuntimeAiSettingsSnapshot> GetAsync(CancellationToken cancellationToken)
    {
        var settings = await GetCurrentSettingsAsync(cancellationToken);

        return new RuntimeAiSettingsSnapshot(
            settings.ImageProvider,
            settings.ImageModel,
            settings.VideoProvider,
            settings.VideoModel,
            settings.PromptProvider,
            settings.PromptModel,
            settings.PromptBaseUrl,
            Unprotect(settings.ProtectedPromptApiKey),
            settings.ImageBaseUrl,
            Unprotect(settings.ProtectedImageApiKey),
            settings.VideoBaseUrl,
            Unprotect(settings.ProtectedVideoApiKey),
            settings.CloudflareAccountId,
            Unprotect(settings.ProtectedCloudflareApiToken),
            Unprotect(settings.ProtectedOpenAiApiKey),
            Unprotect(settings.ProtectedGoogleApiKey),
            settings.InstagramLoginType,
            settings.InstagramUserId,
            settings.InstagramApiVersion,
            settings.InstagramPublicBaseUrl,
            Unprotect(settings.ProtectedInstagramAccessToken),
            settings.InstagramProvider,
            Unprotect(settings.ProtectedBufferApiKey),
            settings.BufferOrganizationId,
            settings.BufferChannelId,
            settings.BufferChannelName,
            settings.DailyPromptLimitPerUser,
            settings.DailyImageLimitPerUser,
            settings.DailyVideoLimitPerUser,
            settings.DailyCaptionLimitPerUser,
            settings.MaxConcurrentOperationsPerUser,
            settings.MaxConcurrentOperationsGlobal,
            settings.BufferOAuthClientId,
            Unprotect(settings.ProtectedBufferOAuthClientSecret),
            settings.MetaOAuthAppId,
            Unprotect(settings.ProtectedMetaOAuthAppSecret));
    }

    public async Task SaveAsync(RuntimeAiSettingsUpdate update, CancellationToken cancellationToken)
    {
        if (!Providers.Contains(update.ImageProvider) && update.ImageProvider != "OpenAI-Compatible"
            || !Providers.Contains(update.PromptProvider) && update.PromptProvider != "OpenAI-Compatible"
            || update.VideoProvider is not ("Cloudflare" or "Google"))
        {
            throw new ArgumentException("ارائه‌دهندهٔ انتخاب‌شده پشتیبانی نمی‌شود.");
        }

        var settings = await GetCurrentSettingsAsync(cancellationToken);
        if (update.PromptProvider == "OpenAI-Compatible"
            && (string.IsNullOrWhiteSpace(update.PromptBaseUrl)
                || (string.IsNullOrWhiteSpace(update.PromptApiKey) && (update.ClearPromptApiKey || string.IsNullOrWhiteSpace(settings.ProtectedPromptApiKey)))))
        {
            throw new ArgumentException("For OpenAI-Compatible prompt generation, enter a Base URL and task-specific API key.");
        }
        if (update.ImageProvider == "OpenAI-Compatible"
            && (string.IsNullOrWhiteSpace(update.ImageBaseUrl)
                || (string.IsNullOrWhiteSpace(update.ImageApiKey) && (update.ClearImageApiKey || string.IsNullOrWhiteSpace(settings.ProtectedImageApiKey)))))
        {
            throw new ArgumentException("For OpenAI-Compatible image generation, enter a Base URL and task-specific API key.");
        }
        settings.ImageProvider = update.ImageProvider;
        settings.ImageModel = update.ImageModel.Trim();
        settings.VideoProvider = update.VideoProvider;
        settings.VideoModel = update.VideoModel.Trim();
        settings.PromptProvider = update.PromptProvider;
        settings.PromptModel = update.PromptModel.Trim();
        settings.PromptBaseUrl = NormalizeBaseUrl(update.PromptBaseUrl);
        settings.ProtectedPromptApiKey = UpdateSecret(settings.ProtectedPromptApiKey, update.PromptApiKey, update.ClearPromptApiKey);
        settings.ImageBaseUrl = NormalizeBaseUrl(update.ImageBaseUrl);
        settings.ProtectedImageApiKey = UpdateSecret(settings.ProtectedImageApiKey, update.ImageApiKey, update.ClearImageApiKey);
        settings.VideoBaseUrl = NormalizeBaseUrl(update.VideoBaseUrl);
        settings.ProtectedVideoApiKey = UpdateSecret(settings.ProtectedVideoApiKey, update.VideoApiKey, update.ClearVideoApiKey);
        settings.CloudflareAccountId = NullIfWhiteSpace(update.CloudflareAccountId);
        settings.ProtectedCloudflareApiToken = UpdateSecret(
            settings.ProtectedCloudflareApiToken,
            update.CloudflareApiToken,
            update.ClearCloudflareApiToken);
        settings.ProtectedOpenAiApiKey = UpdateSecret(
            settings.ProtectedOpenAiApiKey,
            update.OpenAiApiKey,
            update.ClearOpenAiApiKey);
        settings.ProtectedGoogleApiKey = UpdateSecret(
            settings.ProtectedGoogleApiKey,
            update.GoogleApiKey,
            update.ClearGoogleApiKey);
        if (update.InstagramLoginType is not ("Instagram" or "Facebook"))
            throw new ArgumentException("Instagram login type must be Instagram Login or Facebook Login.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(update.InstagramApiVersion, "^v[0-9]{1,2}\\.0$"))
            throw new ArgumentException("Graph API version format must look like v26.0.");
        settings.InstagramLoginType = update.InstagramLoginType;
        settings.InstagramUserId = NullIfWhiteSpace(update.InstagramUserId);
        settings.InstagramApiVersion = update.InstagramApiVersion.Trim();
        settings.InstagramPublicBaseUrl = NormalizePublicBaseUrl(update.InstagramPublicBaseUrl);
        settings.ProtectedInstagramAccessToken = UpdateSecret(
            settings.ProtectedInstagramAccessToken,
            update.InstagramAccessToken,
            update.ClearInstagramAccessToken);
        if (update.InstagramProvider is not ("Meta" or "Buffer"))
            throw new ArgumentException("Instagram provider must be Meta or Buffer.");
        settings.InstagramProvider = update.InstagramProvider;
        settings.ProtectedBufferApiKey = UpdateSecret(settings.ProtectedBufferApiKey, update.BufferApiKey, update.ClearBufferApiKey);
        settings.BufferOrganizationId = NullIfWhiteSpace(update.BufferOrganizationId);
        settings.BufferChannelId = NullIfWhiteSpace(update.BufferChannelId);
        settings.BufferChannelName = NullIfWhiteSpace(update.BufferChannelName);
        settings.DailyPromptLimitPerUser = Math.Clamp(update.DailyPromptLimitPerUser, 0, 5000);
        settings.DailyImageLimitPerUser = Math.Clamp(update.DailyImageLimitPerUser, 0, 5000);
        settings.DailyVideoLimitPerUser = Math.Clamp(update.DailyVideoLimitPerUser, 0, 5000);
        settings.DailyCaptionLimitPerUser = Math.Clamp(update.DailyCaptionLimitPerUser, 0, 5000);
        settings.MaxConcurrentOperationsPerUser = Math.Clamp(update.MaxConcurrentOperationsPerUser, 1, 50);
        settings.MaxConcurrentOperationsGlobal = Math.Clamp(update.MaxConcurrentOperationsGlobal, 1, 500);
        settings.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveAdminAsync(AdminRuntimeSettingsUpdate update, CancellationToken cancellationToken)
    {
        var settings = await GetCurrentSettingsAsync(cancellationToken);
        if (!Providers.Contains(update.ImageProvider) && update.ImageProvider != "OpenAI-Compatible"
            || update.VideoProvider is not ("Cloudflare" or "Google")
            || !Providers.Contains(update.PromptProvider) && update.PromptProvider != "OpenAI-Compatible")
            throw new ArgumentException("Unsupported AI provider.");
        settings.ImageProvider = update.ImageProvider;
        settings.ImageModel = Required(update.ImageModel, 120, nameof(update.ImageModel));
        settings.ImageBaseUrl = NormalizeBaseUrl(update.ImageBaseUrl);
        settings.ProtectedImageApiKey = UpdateSecret(settings.ProtectedImageApiKey, update.ImageApiKey, update.ClearImageApiKey);
        settings.VideoProvider = update.VideoProvider;
        settings.VideoModel = Required(update.VideoModel, 120, nameof(update.VideoModel));
        settings.VideoBaseUrl = NormalizeBaseUrl(update.VideoBaseUrl);
        settings.ProtectedVideoApiKey = UpdateSecret(settings.ProtectedVideoApiKey, update.VideoApiKey, update.ClearVideoApiKey);
        settings.PromptProvider = update.PromptProvider;
        settings.PromptModel = Required(update.PromptModel, 120, nameof(update.PromptModel));
        settings.PromptBaseUrl = NormalizeBaseUrl(update.PromptBaseUrl);
        settings.ProtectedPromptApiKey = UpdateSecret(settings.ProtectedPromptApiKey, update.PromptApiKey, update.ClearPromptApiKey);
        if (update.ImageProvider == "OpenAI-Compatible"
            && (string.IsNullOrWhiteSpace(update.ImageBaseUrl)
                || (string.IsNullOrWhiteSpace(update.ImageApiKey) && (update.ClearImageApiKey || string.IsNullOrWhiteSpace(settings.ProtectedImageApiKey)))))
            throw new ArgumentException("For OpenAI-Compatible image generation, enter a Base URL and task-specific API key.");
        if (update.PromptProvider == "OpenAI-Compatible"
            && (string.IsNullOrWhiteSpace(update.PromptBaseUrl)
                || (string.IsNullOrWhiteSpace(update.PromptApiKey) && (update.ClearPromptApiKey || string.IsNullOrWhiteSpace(settings.ProtectedPromptApiKey)))))
            throw new ArgumentException("For OpenAI-Compatible prompt generation, enter a Base URL and task-specific API key.");
        settings.CloudflareAccountId = NullIfWhiteSpace(update.CloudflareAccountId);
        settings.ProtectedCloudflareApiToken = UpdateSecret(settings.ProtectedCloudflareApiToken, update.CloudflareApiToken, update.ClearCloudflareApiToken);
        settings.ProtectedOpenAiApiKey = UpdateSecret(settings.ProtectedOpenAiApiKey, update.OpenAiApiKey, update.ClearOpenAiApiKey);
        settings.ProtectedGoogleApiKey = UpdateSecret(settings.ProtectedGoogleApiKey, update.GoogleApiKey, update.ClearGoogleApiKey);
        settings.InstagramPublicBaseUrl = NormalizePublicBaseUrl(update.InstagramPublicBaseUrl);
        settings.BufferOAuthClientId = NullIfWhiteSpace(update.BufferOAuthClientId);
        settings.ProtectedBufferOAuthClientSecret = UpdateSecret(settings.ProtectedBufferOAuthClientSecret,
            update.BufferOAuthClientSecret, update.ClearBufferOAuthClientSecret);
        settings.MetaOAuthAppId = NullIfWhiteSpace(update.MetaOAuthAppId);
        settings.ProtectedMetaOAuthAppSecret = UpdateSecret(settings.ProtectedMetaOAuthAppSecret,
            update.MetaOAuthAppSecret, update.ClearMetaOAuthAppSecret);
        settings.DailyPromptLimitPerUser = Math.Clamp(update.DailyPromptLimitPerUser, 0, 5000);
        settings.DailyImageLimitPerUser = Math.Clamp(update.DailyImageLimitPerUser, 0, 5000);
        settings.DailyVideoLimitPerUser = Math.Clamp(update.DailyVideoLimitPerUser, 0, 5000);
        settings.DailyCaptionLimitPerUser = Math.Clamp(update.DailyCaptionLimitPerUser, 0, 5000);
        settings.MaxConcurrentOperationsPerUser = Math.Clamp(update.MaxConcurrentOperationsPerUser, 1, 50);
        settings.MaxConcurrentOperationsGlobal = Math.Clamp(update.MaxConcurrentOperationsGlobal, 1, 500);
        settings.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private string? UpdateSecret(string? current, string? supplied, bool clear)
    {
        if (clear)
        {
            return null;
        }

        var secret = NullIfWhiteSpace(supplied);
        return secret is null ? current : _protector.Protect(secret);
    }

    private async Task<RuntimeAiSetting> GetCurrentSettingsAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var settings = await _db.RuntimeAiSettings.FromSqlRaw(
                "SELECT TOP (1) * FROM dbo.RuntimeAiSettings WITH (UPDLOCK, HOLDLOCK) ORDER BY Id")
            .FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            settings = new RuntimeAiSetting();
            _db.RuntimeAiSettings.Add(settings);
            await _db.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return settings;
    }

    private static string Required(string? value, int maxLength, string name)
    {
        var clean = value?.Trim();
        if (string.IsNullOrWhiteSpace(clean) || clean.Length > maxLength) throw new ArgumentException("Invalid model name.", name);
        return clean;
    }

    private string? Unprotect(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        try
        {
            return _protector.Unprotect(value);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? NormalizeBaseUrl(string? value)
    {
        var baseUrl = NullIfWhiteSpace(value)?.TrimEnd('/');
        if (baseUrl is null) return null;
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps
                && !(uri.Scheme == Uri.UriSchemeHttp && (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase))))
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new ArgumentException("Base URL باید یک نشانی HTTPS معتبر باشد؛ HTTP فقط برای localhost مجاز است.");
        }

        return baseUrl;
    }

    private static string? NormalizePublicBaseUrl(string? value)
    {
        var baseUrl = NullIfWhiteSpace(value)?.TrimEnd('/');
        if (baseUrl is null) return null;
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || uri.IsLoopback)
        {
            throw new ArgumentException("Instagram needs a public HTTPS base URL that Meta can reach; localhost is not supported.");
        }

        return baseUrl;
    }
}
