using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ins4ImageStudio.Data;
using Ins4ImageStudio.Models;
using Ins4ImageStudio.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.WebUtilities;

namespace Ins4ImageStudio.Controllers;

[ApiController]
[Route("api/social")]
[Authorize]
public sealed class SocialOAuthController(
    ImageStudioDbContext db,
    ICurrentUser currentUser,
    IDataProtectionProvider protectionProvider,
    IUserSocialConnectionsService connections,
    IRuntimeAiSettingsService runtimeSettings,
    IHttpClientFactory clients,
    ILogger<SocialOAuthController> logger) : ControllerBase
{
    private readonly IDataProtector _verifierProtector = protectionProvider.CreateProtector("Ins4ImageStudio.OAuth.PkceVerifier.v1");

    [HttpPost("buffer/connect")]
    public async Task<IActionResult> ConnectBuffer(CancellationToken ct)
    {
        var oauthSettings = await runtimeSettings.GetAsync(ct);
        if (string.IsNullOrWhiteSpace(oauthSettings.BufferOAuthClientId))
            return StatusCode(503, new { error = "Buffer OAuth is not configured by the administrator." });
        string callback;
        try { callback = await CallbackAsync("/api/social/buffer/callback", ct); }
        catch (InvalidOperationException) { return StatusCode(503, new { error = "Configure the public HTTPS application URL in administrator settings before connecting Buffer." }); }
        var (state, verifier, challenge) = await CreateFlowAsync("Buffer", ct);
        var query = new Dictionary<string, string?>
        {
            ["client_id"] = oauthSettings.BufferOAuthClientId,
            ["redirect_uri"] = callback,
            ["response_type"] = "code",
            ["scope"] = "posts:read posts:write account:read offline_access",
            ["state"] = state,
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
            ["prompt"] = "consent"
        };
        return Redirect(QueryHelpers.AddQueryString("https://auth.buffer.com/auth", query));
    }

    [HttpGet("buffer/callback")]
    public async Task<IActionResult> BufferCallback([FromQuery] string? code, [FromQuery] string? state,
        [FromQuery] string? error, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state) || error is not null)
            return Redirect("/Settings?buffer=denied");
        string callback;
        try { callback = await CallbackAsync("/api/social/buffer/callback", ct); }
        catch (InvalidOperationException) { return Redirect("/Settings?buffer=missing-public-url"); }
        var flow = await ConsumeFlowAsync("Buffer", state, ct);
        if (flow is null || string.IsNullOrWhiteSpace(flow.Value.CodeVerifier)) return Redirect("/Settings?buffer=invalid-state");
        var oauthSettings = await runtimeSettings.GetAsync(ct);
        var form = new Dictionary<string, string>
        {
            ["client_id"] = oauthSettings.BufferOAuthClientId ?? string.Empty,
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = callback,
            ["code_verifier"] = flow.Value.CodeVerifier
        };
        if (!string.IsNullOrWhiteSpace(oauthSettings.BufferOAuthClientSecret))
            form["client_secret"] = oauthSettings.BufferOAuthClientSecret!;
        try
        {
            using var response = await clients.CreateClient("buffer-oauth").PostAsync("https://auth.buffer.com/token", new FormUrlEncodedContent(form), ct);
            var data = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
            if (!response.IsSuccessStatusCode || !data.TryGetProperty("access_token", out var accessNode))
                return Redirect("/Settings?buffer=exchange-failed");
            var access = accessNode.GetString();
            var refresh = data.TryGetProperty("refresh_token", out var refreshNode) ? refreshNode.GetString() : null;
            var expires = data.TryGetProperty("expires_in", out var expiresNode) && expiresNode.TryGetInt32(out var n) ? n : 3600;
            if (string.IsNullOrWhiteSpace(access)) return Redirect("/Settings?buffer=exchange-failed");
            await connections.SaveBufferOAuthAsync(currentUser.UserId!, access, refresh, expires, ct);
            return Redirect("/Settings?buffer=connected");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogWarning("Buffer OAuth token exchange failed ({ErrorType}).", ex.GetType().Name);
            return Redirect("/Settings?buffer=exchange-failed");
        }
    }

    [HttpPost("meta/connect")]
    public async Task<IActionResult> ConnectMeta(CancellationToken ct)
    {
        var oauthSettings = await runtimeSettings.GetAsync(ct);
        var appId = oauthSettings.MetaOAuthAppId;
        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(oauthSettings.MetaOAuthAppSecret))
            return StatusCode(503, new { error = "Meta OAuth is not configured by the administrator." });
        string callback;
        try { callback = await CallbackAsync("/api/social/meta/callback", ct); }
        catch (InvalidOperationException) { return StatusCode(503, new { error = "Configure the public HTTPS application URL in administrator settings before connecting Meta." }); }
        var (state, _, _) = await CreateFlowAsync("Meta", ct);
        var query = new Dictionary<string, string?>
        {
            ["client_id"] = appId,
            ["redirect_uri"] = callback,
            ["response_type"] = "code",
            ["scope"] = "instagram_business_basic,instagram_business_content_publish",
            ["state"] = state
        };
        return Redirect(QueryHelpers.AddQueryString("https://www.instagram.com/oauth/authorize", query));
    }

    [HttpGet("meta/callback")]
    public async Task<IActionResult> MetaCallback([FromQuery] string? code, [FromQuery] string? state,
        [FromQuery] string? error, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state) || error is not null)
            return Redirect("/Settings?meta=denied");
        string redirectUri;
        try { redirectUri = await CallbackAsync("/api/social/meta/callback", ct); }
        catch (InvalidOperationException) { return Redirect("/Settings?meta=missing-public-url"); }
        if (await ConsumeFlowAsync("Meta", state, ct) is null)
            return Redirect("/Settings?meta=invalid-state");
        var oauthSettings = await runtimeSettings.GetAsync(ct);
        var appId = oauthSettings.MetaOAuthAppId ?? string.Empty;
        var appSecret = oauthSettings.MetaOAuthAppSecret ?? string.Empty;
        try
        {
            using var response = await clients.CreateClient("meta-oauth").PostAsync("https://api.instagram.com/oauth/access_token",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"] = appId,
                    ["client_secret"] = appSecret,
                    ["grant_type"] = "authorization_code",
                    ["redirect_uri"] = redirectUri,
                    ["code"] = code
                }), ct);
            var shortToken = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
            if (!response.IsSuccessStatusCode || !shortToken.TryGetProperty("access_token", out var shortTokenNode))
                return Redirect("/Settings?meta=exchange-failed");
            var token = shortTokenNode.GetString();
            if (string.IsNullOrWhiteSpace(token) || !shortToken.TryGetProperty("user_id", out var accountNode))
                return Redirect("/Settings?meta=exchange-failed");
            var accountId = accountNode.ToString();
            var apiBase = "https://graph.instagram.com/";
            using var longResponse = await clients.CreateClient("meta-oauth").GetAsync(
                QueryHelpers.AddQueryString(apiBase + "access_token", new Dictionary<string, string?>
                {
                    ["grant_type"] = "ig_exchange_token",
                    ["client_secret"] = appSecret,
                    ["access_token"] = token
                }), ct);
            if (!longResponse.IsSuccessStatusCode) return Redirect("/Settings?meta=exchange-failed");
            var longToken = await longResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
            if (!longToken.TryGetProperty("access_token", out var longTokenNode)) return Redirect("/Settings?meta=exchange-failed");
            token = longTokenNode.GetString();
            var expiresIn = longToken.TryGetProperty("expires_in", out var expiryNode) && expiryNode.TryGetInt32(out var seconds) ? seconds : 5_184_000;
            using var profileResponse = await clients.CreateClient("meta-oauth").GetAsync(
                QueryHelpers.AddQueryString(apiBase + "me", new Dictionary<string, string?>
                {
                    ["fields"] = "user_id,username",
                    ["access_token"] = token
                }), ct);
            var profile = profileResponse.IsSuccessStatusCode
                ? await profileResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct)
                : default;
            var name = profile.ValueKind == JsonValueKind.Object && profile.TryGetProperty("username", out var username)
                ? username.GetString() : null;
            await connections.SaveMetaOAuthAsync(currentUser.UserId!, accountId, name, token!, expiresIn, ct);
            return Redirect("/Settings?meta=connected");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogWarning("Meta OAuth token exchange failed ({ErrorType}).", ex.GetType().Name);
            return Redirect("/Settings?meta=exchange-failed");
        }
    }

    private async Task<(string State, string? CodeVerifier, string Provider)?> ConsumeFlowAsync(string provider, string state, CancellationToken ct)
    {
        var stateHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(state)));
        var flow = await db.OAuthFlowStates.AsNoTracking().SingleOrDefaultAsync(x => x.Provider == provider && x.StateHash == stateHash, ct);
        if (flow is null || flow.UserId != currentUser.UserId || flow.CompletedAtUtc is not null || flow.ExpiresAtUtc <= DateTime.UtcNow)
            return null;
        var consumed = await db.OAuthFlowStates.Where(x => x.Id == flow.Id
                && x.CompletedAtUtc == null && x.ExpiresAtUtc > DateTime.UtcNow)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.CompletedAtUtc, DateTime.UtcNow), ct);
        if (consumed != 1) return null;
        var verifier = flow.ProtectedCodeVerifier is null ? null : _verifierProtector.Unprotect(flow.ProtectedCodeVerifier);
        return (state, verifier, provider);
    }

    private async Task<(string State, string? CodeVerifier, string Challenge)> CreateFlowAsync(string provider, CancellationToken ct)
    {
        var state = Base64Url(RandomNumberGenerator.GetBytes(32));
        string? verifier = null;
        string challenge = string.Empty;
        if (provider == "Buffer")
        {
            verifier = Base64Url(RandomNumberGenerator.GetBytes(48));
            challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        }
        db.OAuthFlowStates.Add(new OAuthFlowState
        {
            UserId = currentUser.UserId!,
            Provider = provider,
            StateHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(state))),
            ProtectedCodeVerifier = verifier is null ? null : _verifierProtector.Protect(verifier),
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(10)
        });
        await db.SaveChangesAsync(ct);
        return (state, verifier, challenge);
    }

    private async Task<string> CallbackAsync(string path, CancellationToken ct)
    {
        var origin = (await runtimeSettings.GetAsync(ct)).InstagramPublicBaseUrl;
        if (string.IsNullOrWhiteSpace(origin) || !Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != "https")
            throw new InvalidOperationException("Set SocialOAuth:PublicBaseUrl to the site's public HTTPS origin.");
        return new Uri(uri, path.TrimStart('/')).ToString();
    }

    private static string Base64Url(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
