using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Ins4ImageStudio.Data;
using Ins4ImageStudio.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Ins4ImageStudio.Services;

public sealed record SocialConnectionSummary(
    string Provider, string? AccountName, string? ExternalAccountId, string? OrganizationId,
    string? ChannelId, string? ChannelName, string? LoginType, DateTime? ExpiresAtUtc, string Status,
    bool HasCredential);

public sealed record SocialPublishingCredentials(
    string Provider, string AccessToken, string? RefreshToken, string? InstagramUserId,
    string? LoginType, string? ApiVersion, string? OrganizationId, string? ChannelId,
    string? ChannelName, DateTime? ExpiresAtUtc);

public interface IUserSocialConnectionsService
{
    Task<IReadOnlyList<SocialConnectionSummary>> GetMineAsync(CancellationToken ct);
    Task<SocialPublishingCredentials?> GetForPublishingAsync(string userId, string provider, CancellationToken ct);
    Task<SocialConnectionSummary?> GetMineAsync(string provider, CancellationToken ct);
    Task SaveBufferOAuthAsync(string userId, string accessToken, string? refreshToken, int? expiresIn, CancellationToken ct);
    Task SaveMetaOAuthAsync(string userId, string accountId, string? accountName, string accessToken, int expiresIn, CancellationToken ct);
    Task SaveBufferSelectionAsync(string organizationId, string? channelId, string? channelName, CancellationToken ct);
    Task SetPreferredProviderAsync(string provider, CancellationToken ct);
    Task<string> GetPreferredProviderAsync(CancellationToken ct);
    Task DisconnectMineAsync(string provider, CancellationToken ct);
    Task<bool> ImportLegacyConnectionAsync(string userId, CancellationToken ct);
    Task MarkReauthenticationRequiredAsync(string userId, string provider, CancellationToken ct);
}

public sealed class UserSocialConnectionsService(
    ImageStudioDbContext db,
    ICurrentUser currentUser,
    IDataProtectionProvider protectionProvider,
    IHttpClientFactory clients,
    IRuntimeAiSettingsService runtimeSettings,
    IConfiguration configuration,
    ILogger<UserSocialConnectionsService> logger) : IUserSocialConnectionsService
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> RefreshLocks = new(StringComparer.Ordinal);
    private readonly IDataProtector _protector = protectionProvider.CreateProtector("Ins4ImageStudio.UserSocialConnections.Secrets.v1");

    public async Task<IReadOnlyList<SocialConnectionSummary>> GetMineAsync(CancellationToken ct) =>
        await db.UserSocialConnections.AsNoTracking().OrderBy(x => x.Provider)
            .Select(x => new SocialConnectionSummary(x.Provider, x.AccountName, x.ExternalAccountId,
                x.OrganizationId, x.ChannelId, x.ChannelName, x.LoginType, x.AccessTokenExpiresAtUtc,
                x.Status, x.ProtectedAccessToken != null))
            .ToListAsync(ct);

    public async Task<SocialConnectionSummary?> GetMineAsync(string provider, CancellationToken ct) =>
        await db.UserSocialConnections.AsNoTracking().Where(x => x.Provider == NormalizeProvider(provider))
            .Select(x => new SocialConnectionSummary(x.Provider, x.AccountName, x.ExternalAccountId,
                x.OrganizationId, x.ChannelId, x.ChannelName, x.LoginType, x.AccessTokenExpiresAtUtc,
                x.Status, x.ProtectedAccessToken != null)).SingleOrDefaultAsync(ct);

    public async Task<SocialPublishingCredentials?> GetForPublishingAsync(string userId, string provider, CancellationToken ct)
    {
        RequireCurrentUser(userId);
        provider = NormalizeProvider(provider);
        if (provider == "Buffer") return await GetFreshBufferCredentialsAsync(userId, ct);
        var connection = await db.UserSocialConnections.SingleOrDefaultAsync(x => x.Provider == provider, ct);
        if (connection is null || connection.Status != "Connected" || string.IsNullOrWhiteSpace(connection.ProtectedAccessToken)) return null;
        var token = Unprotect(connection.ProtectedAccessToken);
        if (connection.AccessTokenExpiresAtUtc is { } expires && expires <= DateTime.UtcNow.AddDays(2))
        {
            await MarkReauthenticationRequiredAsync(userId, provider, ct);
            return null;
        }
        return new SocialPublishingCredentials(provider, token, null, connection.ExternalAccountId,
            connection.LoginType, connection.ApiVersion, connection.OrganizationId, connection.ChannelId,
            connection.ChannelName, connection.AccessTokenExpiresAtUtc);
    }

    public Task SaveBufferOAuthAsync(string userId, string accessToken, string? refreshToken, int? expiresIn, CancellationToken ct) =>
        SaveAsync(userId, "Buffer", connection =>
        {
            connection.ProtectedAccessToken = _protector.Protect(accessToken);
            connection.ProtectedRefreshToken = string.IsNullOrWhiteSpace(refreshToken) ? null : _protector.Protect(refreshToken);
            connection.AccessTokenExpiresAtUtc = expiresIn is > 0 ? DateTime.UtcNow.AddSeconds(expiresIn.Value) : null;
            connection.Status = "Connected";
            connection.UpdatedAtUtc = DateTime.UtcNow;
        }, ct);

    public Task SaveMetaOAuthAsync(string userId, string accountId, string? accountName, string accessToken, int expiresIn, CancellationToken ct) =>
        SaveAsync(userId, "Meta", connection =>
        {
            connection.ExternalAccountId = accountId;
            connection.AccountName = accountName;
            connection.LoginType = "Instagram";
            connection.ApiVersion = configuration["Meta:ApiVersion"] ?? "v26.0";
            connection.ProtectedAccessToken = _protector.Protect(accessToken);
            connection.AccessTokenExpiresAtUtc = DateTime.UtcNow.AddSeconds(expiresIn);
            connection.Status = "Connected";
            connection.UpdatedAtUtc = DateTime.UtcNow;
        }, ct);

    public async Task SaveBufferSelectionAsync(string organizationId, string? channelId, string? channelName, CancellationToken ct)
    {
        var connection = await GetMineEntityAsync("Buffer", ct);
        if (connection is null || string.IsNullOrWhiteSpace(connection.ProtectedAccessToken))
            throw new InvalidOperationException("Connect your Buffer account before choosing a channel.");
        connection.OrganizationId = NullIfWhiteSpace(organizationId);
        connection.ChannelId = NullIfWhiteSpace(channelId);
        connection.ChannelName = NullIfWhiteSpace(channelName);
        connection.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task SetPreferredProviderAsync(string provider, CancellationToken ct)
    {
        provider = NormalizeProvider(provider);
        var user = await db.Users.SingleAsync(x => x.Id == currentUser.UserId, ct);
        var connection = await db.UserSocialConnections.SingleOrDefaultAsync(x => x.Provider == provider, ct);
        if (connection?.Status != "Connected") throw new InvalidOperationException("Connect and configure this provider before selecting it.");
        user.PreferredPublishingProvider = provider;
        await db.SaveChangesAsync(ct);
    }

    public async Task<string> GetPreferredProviderAsync(CancellationToken ct) =>
        await db.Users.Where(x => x.Id == currentUser.UserId).Select(x => x.PreferredPublishingProvider).SingleAsync(ct);

    public async Task DisconnectMineAsync(string provider, CancellationToken ct)
    {
        var connection = await GetMineEntityAsync(provider, ct);
        if (connection is null) return;
        db.UserSocialConnections.Remove(connection);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> ImportLegacyConnectionAsync(string userId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var legacy = await db.RuntimeAiSettings.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (legacy is null || legacy.InstagramProvider is not ("Meta" or "Buffer")) return false;
        var provider = legacy.InstagramProvider;
        var existing = await db.UserSocialConnections.IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.UserId == userId && x.Provider == provider, ct);
        var connection = existing ?? new UserSocialConnection { UserId = userId, Provider = provider };
        if (provider == "Buffer" && !string.IsNullOrWhiteSpace(legacy.ProtectedBufferApiKey))
        {
            var oldProtector = protectionProvider.CreateProtector("Ins4ImageStudio.RuntimeAiSettings.Secrets.v1");
            string oldToken;
            try { oldToken = oldProtector.Unprotect(legacy.ProtectedBufferApiKey); }
            catch (CryptographicException) { return false; }
            connection.ProtectedAccessToken = _protector.Protect(oldToken);
            connection.OrganizationId = legacy.BufferOrganizationId;
            connection.ChannelId = legacy.BufferChannelId;
            connection.ChannelName = legacy.BufferChannelName;
            connection.Status = "ReauthenticationRequired";
        }
        else if (provider == "Meta" && !string.IsNullOrWhiteSpace(legacy.ProtectedInstagramAccessToken))
        {
            var oldProtector = protectionProvider.CreateProtector("Ins4ImageStudio.RuntimeAiSettings.Secrets.v1");
            string oldToken;
            try { oldToken = oldProtector.Unprotect(legacy.ProtectedInstagramAccessToken); }
            catch (CryptographicException) { return false; }
            connection.ProtectedAccessToken = _protector.Protect(oldToken);
            connection.ExternalAccountId = legacy.InstagramUserId;
            connection.LoginType = legacy.InstagramLoginType;
            connection.ApiVersion = legacy.InstagramApiVersion;
            connection.Status = "ReauthenticationRequired";
        }
        else return false;
        connection.UpdatedAtUtc = DateTime.UtcNow;
        if (existing is null) db.UserSocialConnections.Add(connection);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task MarkReauthenticationRequiredAsync(string userId, string provider, CancellationToken ct)
    {
        RequireCurrentUser(userId);
        var connection = await GetMineEntityAsync(provider, ct);
        if (connection is null) return;
        connection.Status = "ReauthenticationRequired";
        connection.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private async Task<SocialPublishingCredentials?> GetFreshBufferCredentialsAsync(string userId, CancellationToken ct)
    {
        var gate = RefreshLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            var connection = await GetMineEntityAsync("Buffer", ct);
            if (connection is null || connection.Status != "Connected" || string.IsNullOrWhiteSpace(connection.ProtectedAccessToken)) return null;
            if (connection.AccessTokenExpiresAtUtc is { } expires && expires <= DateTime.UtcNow.AddMinutes(2))
            {
                var oauthSettings = await runtimeSettings.GetAsync(ct);
                var clientId = oauthSettings.BufferOAuthClientId ?? configuration["Buffer:ClientId"];
                var clientSecret = oauthSettings.BufferOAuthClientSecret ?? configuration["Buffer:ClientSecret"];
                if (string.IsNullOrWhiteSpace(connection.ProtectedRefreshToken)
                    || string.IsNullOrWhiteSpace(clientId))
                {
                    connection.Status = "ReauthenticationRequired";
                    await db.SaveChangesAsync(ct);
                    return null;
                }
                var form = new Dictionary<string, string>
                {
                    ["client_id"] = clientId!,
                    ["grant_type"] = "refresh_token",
                    ["refresh_token"] = Unprotect(connection.ProtectedRefreshToken)
                };
                if (!string.IsNullOrWhiteSpace(clientSecret))
                    form["client_secret"] = clientSecret!;
                using var response = await clients.CreateClient("buffer-oauth").PostAsync("https://auth.buffer.com/token", new FormUrlEncodedContent(form), ct);
                if (!response.IsSuccessStatusCode)
                {
                    connection.Status = "ReauthenticationRequired";
                    await db.SaveChangesAsync(ct);
                    return null;
                }
                var tokens = await response.Content.ReadFromJsonAsync<OAuthTokenResponse>(cancellationToken: ct);
                if (tokens?.AccessToken is null || tokens.RefreshToken is null)
                {
                    connection.Status = "ReauthenticationRequired";
                    await db.SaveChangesAsync(ct);
                    return null;
                }
                connection.ProtectedAccessToken = _protector.Protect(tokens.AccessToken);
                connection.ProtectedRefreshToken = _protector.Protect(tokens.RefreshToken);
                connection.AccessTokenExpiresAtUtc = DateTime.UtcNow.AddSeconds(tokens.ExpiresIn ?? 3600);
                connection.Status = "Connected";
                connection.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
            }
            return new SocialPublishingCredentials("Buffer", Unprotect(connection.ProtectedAccessToken),
                connection.ProtectedRefreshToken is null ? null : Unprotect(connection.ProtectedRefreshToken),
                null, null, null, connection.OrganizationId, connection.ChannelId, connection.ChannelName,
                connection.AccessTokenExpiresAtUtc);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Refreshing Buffer authorization failed for the current user.");
            return null;
        }
        finally { gate.Release(); }
    }

    private async Task SaveAsync(string userId, string provider, Action<UserSocialConnection> update, CancellationToken ct)
    {
        RequireCurrentUser(userId);
        var connection = await GetMineEntityAsync(provider, ct);
        if (connection is null)
        {
            connection = new UserSocialConnection { UserId = userId, Provider = provider };
            db.UserSocialConnections.Add(connection);
        }
        update(connection);
        await db.SaveChangesAsync(ct);
    }

    private Task<UserSocialConnection?> GetMineEntityAsync(string provider, CancellationToken ct) =>
        db.UserSocialConnections.SingleOrDefaultAsync(x => x.Provider == NormalizeProvider(provider), ct);

    private string Unprotect(string value) => _protector.Unprotect(value);

    private void RequireCurrentUser(string userId)
    {
        if (string.IsNullOrWhiteSpace(currentUser.UserId) || !string.Equals(currentUser.UserId, userId, StringComparison.Ordinal))
            throw new UnauthorizedAccessException("The requested social connection does not belong to the signed-in account.");
    }

    private static string NormalizeProvider(string provider) => provider switch
    {
        "Meta" => "Meta",
        "Buffer" => "Buffer",
        _ => throw new ArgumentOutOfRangeException(nameof(provider))
    };

    private static string? NullIfWhiteSpace(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record OAuthTokenResponse(string? AccessToken, string? RefreshToken, int? ExpiresIn);
}
