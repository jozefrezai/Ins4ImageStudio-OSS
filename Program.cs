using System.Threading.RateLimiting;
using Ins4ImageStudio.Data;
using Ins4ImageStudio.Models;
using Ins4ImageStudio.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

var dataProtectionPath = builder.Configuration["DataProtection:KeysPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, ".app-data", "data-protection-keys");
dataProtectionPath = Path.GetFullPath(dataProtectionPath);
var webRootPath = Path.GetFullPath(builder.Environment.WebRootPath ?? Path.Combine(builder.Environment.ContentRootPath, "wwwroot"));
var webRootPrefix = webRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
if (dataProtectionPath.Equals(webRootPath, StringComparison.OrdinalIgnoreCase)
    || dataProtectionPath.StartsWith(webRootPrefix, StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Data Protection keys must be stored outside wwwroot.");
Directory.CreateDirectory(dataProtectionPath);
builder.Services.AddDataProtection()
    .SetApplicationName("Ins4ImageStudio")
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath));

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddDbContext<ImageStudioDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = false;
    options.Password.RequiredLength = 12;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.AllowedForNewUsers = true;
})
.AddEntityFrameworkStores<ImageStudioDbContext>()
.AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "Ins4ImageStudio.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Events.OnValidatePrincipal = async context =>
    {
        var userId = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var manager = context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var user = userId is null ? null : await manager.FindByIdAsync(userId);
        if (user is null || !user.IsActive)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        }
    };
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }
        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }
        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddRazorPages();
builder.Services.AddControllers(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

builder.Services.AddScoped<IRuntimeAiSettingsService, RuntimeAiSettingsService>();
builder.Services.AddScoped<IUserSocialConnectionsService, UserSocialConnectionsService>();
builder.Services.AddScoped<IPrivateMediaStorage, PrivateMediaStorage>();
builder.Services.AddScoped<IMediaShareLinks, MediaShareLinks>();
builder.Services.AddScoped<IUsageQuotaService, UsageQuotaService>();
builder.Services.AddScoped<IAccountEmailSender, SmtpAccountEmailSender>();
builder.Services.AddScoped<ILegacyDataMigrationService, LegacyDataMigrationService>();
builder.Services.AddScoped<IImagePromptPlanningService, ImagePromptPlanningService>();
builder.Services.AddScoped<IInstagramCaptionService, InstagramCaptionService>();
builder.Services.AddScoped<IInstagramPublishingService, InstagramPublishingService>();
builder.Services.AddScoped<BufferPublishingService>();

builder.Services.AddHttpClient("buffer", client => client.Timeout = TimeSpan.FromSeconds(45));
builder.Services.AddHttpClient("buffer-oauth", client => client.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddHttpClient("meta-oauth", client => client.Timeout = TimeSpan.FromSeconds(45));
builder.Services.Configure<CloudflareImageOptions>(builder.Configuration.GetSection("Cloudflare"));
builder.Services.Configure<CloudflareVideoOptions>(builder.Configuration.GetSection("Cloudflare"));
builder.Services.AddHttpClient<CloudflareImageGenerationService>((services, client) =>
{
    var options = services.GetRequiredService<IOptions<CloudflareImageOptions>>().Value;
    client.BaseAddress = new Uri("https://api.cloudflare.com/client/v4/");
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 30, 300));
});
builder.Services.AddHttpClient<CloudflareVideoGenerationService>((services, client) =>
{
    var options = services.GetRequiredService<IOptions<CloudflareVideoOptions>>().Value;
    client.BaseAddress = new Uri("https://api.cloudflare.com/client/v4/");
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 60, 600));
});
builder.Services.AddHttpClient("openai-image", client =>
{
    client.BaseAddress = new Uri("https://api.openai.com/v1/");
    client.Timeout = TimeSpan.FromMinutes(5);
});
builder.Services.AddHttpClient("openai-compatible", client => client.Timeout = TimeSpan.FromMinutes(10));
builder.Services.AddHttpClient("google-ai", client =>
{
    client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/");
    client.Timeout = TimeSpan.FromMinutes(10);
});
builder.Services.AddHttpClient("cloudflare-text", client =>
{
    client.BaseAddress = new Uri("https://api.cloudflare.com/client/v4/");
    client.Timeout = TimeSpan.FromMinutes(3);
});
builder.Services.AddHttpClient("instagram-publishing", client => client.Timeout = TimeSpan.FromMinutes(5));
builder.Services.AddHttpClient("google-video-download", client => client.Timeout = TimeSpan.FromMinutes(2))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHttpClient("generated-video-download", client => client.Timeout = TimeSpan.FromMinutes(2))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<IImageGenerationService, ConfigurableImageGenerationService>();
builder.Services.AddScoped<IVideoGenerationService, ConfigurableVideoGenerationService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    foreach (var policy in new[] { ("image-generation", 10), ("prompt-planning", 8), ("video-generation", 3), ("account", 15) })
    {
        options.AddPolicy(policy.Item1, context => RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: policy.Item1 == "account"
                ? context.Connection.RemoteIpAddress?.ToString() ?? "unknown"
                : context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "anonymous",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = policy.Item2,
                Window = TimeSpan.FromMinutes(policy.Item1 == "account" ? 15 : 10),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    }
});

var app = builder.Build();

if (args.Contains("--migrate", StringComparer.OrdinalIgnoreCase))
{
    await using var scope = app.Services.CreateAsyncScope();
    await LegacySchemaUpgrade.ApplyAsync(scope.ServiceProvider.GetRequiredService<ImageStudioDbContext>());
    return;
}
if (args.Contains("--create-admin", StringComparer.OrdinalIgnoreCase))
{
    await AdminBootstrap.CreateFirstAdminAsync(app.Services);
    return;
}
if (args.Contains("--assign-legacy-data", StringComparer.OrdinalIgnoreCase))
{
    await LegacyDataBootstrap.AssignAsync(app.Services);
    return;
}

if (builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    app.Logger.LogWarning("Database migrations were explicitly enabled for startup; applying the safe schema upgrade before serving requests.");
    await using var migrationScope = app.Services.CreateAsyncScope();
    var db = migrationScope.ServiceProvider.GetRequiredService<ImageStudioDbContext>();
    await LegacySchemaUpgrade.ApplyAsync(db);
    app.Logger.LogInformation("Database migration check completed.");
}

var adminResetRequested = builder.Configuration.GetValue<bool>("AdminBootstrap:ResetExistingPassword");
var adminResetUsername = builder.Configuration["AdminBootstrap:Username"]?.Trim();
if (adminResetRequested)
    app.Logger.LogInformation("Admin password bootstrap reset is enabled for configured account {AdminUsername}.", adminResetUsername);

try
{
    await AdminBootstrap.CreateConfiguredFirstAdminAsync(app.Services, builder.Configuration);
    if (adminResetRequested)
        app.Logger.LogInformation("Admin password bootstrap reset completed for configured account {AdminUsername}.", adminResetUsername);
}
catch (Exception ex)
{
    // A failed optional first-admin bootstrap must not take the whole website offline.
    // The exception remains in host logs so missing settings/schema can be corrected.
    app.Logger.LogError(ex, "Configured first-admin setup did not complete. The application will start without creating that account.");
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    try { await next(); }
    catch (UsageQuotaExceededException ex) when (!context.Response.HasStarted)
    {
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new { success = false, error = ex.Message });
    }
});

app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/generated-images")
        || context.Request.Path.StartsWithSegments("/generated-videos")
        || context.Request.Path.StartsWithSegments("/mannequins")
        || context.Request.Path.StartsWithSegments("/instagram-publish"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.MapRazorPages();

app.Run();

public partial class Program;
