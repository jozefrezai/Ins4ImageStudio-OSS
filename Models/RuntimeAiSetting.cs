namespace Ins4ImageStudio.Models;

public sealed class RuntimeAiSetting
{
    public int Id { get; set; }
    public string ImageProvider { get; set; } = "Mock";
    public string ImageModel { get; set; } = "local-placeholder";
    public string VideoProvider { get; set; } = "Cloudflare";
    public string VideoModel { get; set; } = "xai/grok-imagine-video";
    public string PromptProvider { get; set; } = "Mock";
    public string PromptModel { get; set; } = "local-template";
    public string? PromptBaseUrl { get; set; }
    public string? ProtectedPromptApiKey { get; set; }
    public string? ImageBaseUrl { get; set; }
    public string? ProtectedImageApiKey { get; set; }
    public string? VideoBaseUrl { get; set; }
    public string? ProtectedVideoApiKey { get; set; }
    public string? CloudflareAccountId { get; set; }
    public string? ProtectedCloudflareApiToken { get; set; }
    public string? ProtectedOpenAiApiKey { get; set; }
    public string? ProtectedGoogleApiKey { get; set; }
    public string InstagramLoginType { get; set; } = "Instagram";
    public string? InstagramUserId { get; set; }
    public string InstagramApiVersion { get; set; } = "v26.0";
    public string? InstagramPublicBaseUrl { get; set; }
    public string? ProtectedInstagramAccessToken { get; set; }
    public string InstagramProvider { get; set; } = "Meta";
    public string? ProtectedBufferApiKey { get; set; }
    public string? BufferOrganizationId { get; set; }
    public string? BufferChannelId { get; set; }
    public string? BufferChannelName { get; set; }
    public string? BufferOAuthClientId { get; set; }
    public string? ProtectedBufferOAuthClientSecret { get; set; }
    public string? MetaOAuthAppId { get; set; }
    public string? ProtectedMetaOAuthAppSecret { get; set; }
    public int DailyPromptLimitPerUser { get; set; } = 30;
    public int DailyImageLimitPerUser { get; set; } = 20;
    public int DailyVideoLimitPerUser { get; set; } = 5;
    public int DailyCaptionLimitPerUser { get; set; } = 30;
    public int MaxConcurrentOperationsPerUser { get; set; } = 2;
    public int MaxConcurrentOperationsGlobal { get; set; } = 8;
    public DateTime UpdatedAtUtc { get; set; }
}
