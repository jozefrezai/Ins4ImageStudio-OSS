using System.ComponentModel.DataAnnotations;
using Ins4ImageStudio.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Ins4ImageStudio.Pages.Admin;

[Authorize(Roles = "Admin")]
public sealed class SettingsModel(IRuntimeAiSettingsService settings) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public bool HasImageKey { get; private set; }
    public bool HasVideoKey { get; private set; }
    public bool HasPromptKey { get; private set; }
    public bool HasCloudflareToken { get; private set; }
    public bool HasOpenAiKey { get; private set; }
    public bool HasGoogleKey { get; private set; }
    public bool HasBufferOAuthSecret { get; private set; }
    public bool HasMetaOAuthSecret { get; private set; }
    [TempData] public string? Status { get; set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var value = await settings.GetAsync(ct);
        Input = new InputModel
        {
            ImageProvider = value.ImageProvider,
            ImageModel = value.ImageModel,
            ImageBaseUrl = value.ImageBaseUrl,
            VideoProvider = value.VideoProvider,
            VideoModel = value.VideoModel,
            VideoBaseUrl = value.VideoBaseUrl,
            PromptProvider = value.PromptProvider,
            PromptModel = value.PromptModel,
            PromptBaseUrl = value.PromptBaseUrl,
            CloudflareAccountId = value.CloudflareAccountId,
            InstagramPublicBaseUrl = value.InstagramPublicBaseUrl,
            DailyPromptLimitPerUser = value.DailyPromptLimitPerUser,
            DailyImageLimitPerUser = value.DailyImageLimitPerUser,
            DailyVideoLimitPerUser = value.DailyVideoLimitPerUser,
            DailyCaptionLimitPerUser = value.DailyCaptionLimitPerUser,
            MaxConcurrentOperationsPerUser = value.MaxConcurrentOperationsPerUser,
            MaxConcurrentOperationsGlobal = value.MaxConcurrentOperationsGlobal,
            BufferOAuthClientId = value.BufferOAuthClientId,
            MetaOAuthAppId = value.MetaOAuthAppId
        };
        HasImageKey = !string.IsNullOrWhiteSpace(value.ImageApiKey);
        HasVideoKey = !string.IsNullOrWhiteSpace(value.VideoApiKey);
        HasPromptKey = !string.IsNullOrWhiteSpace(value.PromptApiKey);
        HasCloudflareToken = !string.IsNullOrWhiteSpace(value.CloudflareApiToken);
        HasOpenAiKey = !string.IsNullOrWhiteSpace(value.OpenAiApiKey);
        HasGoogleKey = !string.IsNullOrWhiteSpace(value.GoogleApiKey);
        HasBufferOAuthSecret = !string.IsNullOrWhiteSpace(value.BufferOAuthClientSecret);
        HasMetaOAuthSecret = !string.IsNullOrWhiteSpace(value.MetaOAuthAppSecret);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid) { await OnGetAsync(ct); return Page(); }
        try
        {
            await settings.SaveAdminAsync(new AdminRuntimeSettingsUpdate(
                Input.ImageProvider, Input.ImageModel, Input.ImageBaseUrl, Input.ImageApiKey, Input.ClearImageApiKey,
                Input.VideoProvider, Input.VideoModel, Input.VideoBaseUrl, Input.VideoApiKey, Input.ClearVideoApiKey,
                Input.PromptProvider, Input.PromptModel, Input.PromptBaseUrl, Input.PromptApiKey, Input.ClearPromptApiKey,
                Input.CloudflareAccountId, Input.CloudflareApiToken, Input.ClearCloudflareToken,
                Input.OpenAiApiKey, Input.ClearOpenAiKey, Input.GoogleApiKey, Input.ClearGoogleKey,
                Input.InstagramPublicBaseUrl, Input.DailyPromptLimitPerUser, Input.DailyImageLimitPerUser,
                Input.DailyVideoLimitPerUser, Input.DailyCaptionLimitPerUser, Input.MaxConcurrentOperationsPerUser,
                Input.MaxConcurrentOperationsGlobal, Input.BufferOAuthClientId, Input.BufferOAuthClientSecret,
                Input.ClearBufferOAuthSecret, Input.MetaOAuthAppId, Input.MetaOAuthAppSecret,
                Input.ClearMetaOAuthSecret), ct);
            Status = "تنظیمات سراسری ذخیره شد. مقدار کلیدهای ذخیره‌شده نمایش داده نمی‌شود.";
            return RedirectToPage();
        }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await OnGetAsync(ct);
            return Page();
        }
    }

    public sealed class InputModel
    {
        [Required, StringLength(20)] public string ImageProvider { get; set; } = "Cloudflare";
        [Required, StringLength(120)] public string ImageModel { get; set; } = "";
        [StringLength(500)] public string? ImageBaseUrl { get; set; }
        public string? ImageApiKey { get; set; }
        public bool ClearImageApiKey { get; set; }
        [Required, StringLength(20)] public string VideoProvider { get; set; } = "Cloudflare";
        [Required, StringLength(120)] public string VideoModel { get; set; } = "";
        [StringLength(500)] public string? VideoBaseUrl { get; set; }
        public string? VideoApiKey { get; set; }
        public bool ClearVideoApiKey { get; set; }
        [Required, StringLength(20)] public string PromptProvider { get; set; } = "Cloudflare";
        [Required, StringLength(120)] public string PromptModel { get; set; } = "";
        [StringLength(500)] public string? PromptBaseUrl { get; set; }
        public string? PromptApiKey { get; set; }
        public bool ClearPromptApiKey { get; set; }
        public string? CloudflareAccountId { get; set; }
        public string? CloudflareApiToken { get; set; }
        public bool ClearCloudflareToken { get; set; }
        public string? OpenAiApiKey { get; set; }
        public bool ClearOpenAiKey { get; set; }
        public string? GoogleApiKey { get; set; }
        public bool ClearGoogleKey { get; set; }
        public string? InstagramPublicBaseUrl { get; set; }
        public string? BufferOAuthClientId { get; set; }
        public string? BufferOAuthClientSecret { get; set; }
        public bool ClearBufferOAuthSecret { get; set; }
        public string? MetaOAuthAppId { get; set; }
        public string? MetaOAuthAppSecret { get; set; }
        public bool ClearMetaOAuthSecret { get; set; }
        [Range(0, 5000)] public int DailyPromptLimitPerUser { get; set; } = 30;
        [Range(0, 5000)] public int DailyImageLimitPerUser { get; set; } = 20;
        [Range(0, 5000)] public int DailyVideoLimitPerUser { get; set; } = 5;
        [Range(0, 5000)] public int DailyCaptionLimitPerUser { get; set; } = 30;
        [Range(1, 50)] public int MaxConcurrentOperationsPerUser { get; set; } = 2;
        [Range(1, 500)] public int MaxConcurrentOperationsGlobal { get; set; } = 8;
    }
}
