using System.ComponentModel.DataAnnotations;
using Ins4ImageStudio.Services;
using Ins4ImageStudio.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Ins4ImageStudio.Pages;

[Authorize]
public sealed class SettingsModel(
    IUserSocialConnectionsService socialConnections,
    IRuntimeAiSettingsService runtimeSettings,
    UserManager<ApplicationUser> users) : PageModel
{
    public IReadOnlyList<SocialConnectionSummary> Connections { get; private set; } = [];
    public string PreferredProvider { get; private set; } = "Buffer";
    public bool BufferOAuthConfigured { get; private set; }
    public bool MetaOAuthConfigured { get; private set; }
    public bool PublicHttpsConfigured { get; private set; }
    public string UserName { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
    public string Email { get; private set; } = "";
    public string PromptProvider { get; private set; } = "";
    public string PromptModel { get; private set; } = "";
    public string ImageProvider { get; private set; } = "";
    public string ImageModel { get; private set; } = "";
    public string VideoProvider { get; private set; } = "";
    public string VideoModel { get; private set; } = "";
    public int DailyPromptLimit { get; private set; }
    public int DailyImageLimit { get; private set; }
    public int DailyVideoLimit { get; private set; }
    public int DailyCaptionLimit { get; private set; }
    public int ConcurrentLimit { get; private set; }
    [TempData] public string? Status { get; set; }
    [BindProperty] public SelectProviderInput Input { get; set; } = new();

    public async Task OnGetAsync(CancellationToken ct)
    {
        await LoadAsync(ct);
        var status = Request.Query["buffer"].ToString();
        if (status.Length == 0) status = Request.Query["meta"].ToString();
        Status ??= status switch
        {
            "connected" => "اتصال حساب با موفقیت ثبت شد.",
            "denied" => "اتصال لغو شد؛ حسابی متصل نشد.",
            "invalid-state" => "درخواست اتصال منقضی یا نامعتبر بود؛ دوباره شروع کنید.",
            "exchange-failed" => "ارائه‌دهنده نتوانست اتصال را کامل کند. تنظیمات اپ OAuth و مجوزها را بررسی کنید.",
            _ => null
        };
    }

    public async Task<IActionResult> OnPostSelectAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid) { await LoadAsync(ct); return Page(); }
        try
        {
            await socialConnections.SetPreferredProviderAsync(Input.Provider, ct);
            Status = "مقصد انتشار پیش‌فرض تغییر کرد.";
            return RedirectToPage();
        }
        catch (InvalidOperationException ex) { ModelState.AddModelError(string.Empty, ex.Message); await LoadAsync(ct); return Page(); }
    }

    public async Task<IActionResult> OnPostDisconnectMetaAsync(CancellationToken ct)
    {
        await socialConnections.DisconnectMineAsync("Meta", ct);
        Status = "اتصال Meta فقط از حساب شما حذف شد.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDisconnectBufferAsync(CancellationToken ct)
    {
        await socialConnections.DisconnectMineAsync("Buffer", ct);
        Status = "اتصال Buffer فقط از حساب شما حذف شد.";
        return RedirectToPage();
    }

    private async Task LoadAsync(CancellationToken ct)
    {
        var user = await users.GetUserAsync(User) ?? throw new InvalidOperationException("Account is unavailable.");
        UserName = user.UserName ?? "";
        DisplayName = user.DisplayName;
        Email = user.Email ?? "";
        Connections = await socialConnections.GetMineAsync(ct);
        PreferredProvider = await socialConnections.GetPreferredProviderAsync(ct);
        var settings = await runtimeSettings.GetAsync(ct);
        PromptProvider = settings.PromptProvider;
        PromptModel = settings.PromptModel;
        ImageProvider = settings.ImageProvider;
        ImageModel = settings.ImageModel;
        VideoProvider = settings.VideoProvider;
        VideoModel = settings.VideoModel;
        DailyPromptLimit = settings.DailyPromptLimitPerUser;
        DailyImageLimit = settings.DailyImageLimitPerUser;
        DailyVideoLimit = settings.DailyVideoLimitPerUser;
        DailyCaptionLimit = settings.DailyCaptionLimitPerUser;
        ConcurrentLimit = settings.MaxConcurrentOperationsPerUser;
        PublicHttpsConfigured = Uri.TryCreate(settings.InstagramPublicBaseUrl, UriKind.Absolute, out var url)
            && url.Scheme == Uri.UriSchemeHttps;
        BufferOAuthConfigured = !string.IsNullOrWhiteSpace(settings.BufferOAuthClientId);
        MetaOAuthConfigured = !string.IsNullOrWhiteSpace(settings.MetaOAuthAppId)
            && !string.IsNullOrWhiteSpace(settings.MetaOAuthAppSecret);
        Input.Provider = PreferredProvider;
    }

    public sealed class SelectProviderInput
    {
        [Required, RegularExpression("^(Meta|Buffer)$")] public string Provider { get; set; } = "Buffer";
    }
}
