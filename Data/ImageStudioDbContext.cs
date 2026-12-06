using Ins4ImageStudio.Models;
using Ins4ImageStudio.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Ins4ImageStudio.Data;

public sealed class ImageStudioDbContext(
    DbContextOptions<ImageStudioDbContext> options,
    ICurrentUser currentUser) : IdentityDbContext<ApplicationUser>(options)
{
    private string? CurrentUserId => currentUser.UserId;

    public DbSet<GeneratedImage> GeneratedImages => Set<GeneratedImage>();
    public DbSet<GeneratedVideo> GeneratedVideos => Set<GeneratedVideo>();
    public DbSet<Mannequin> Mannequins => Set<Mannequin>();
    public DbSet<RuntimeAiSetting> RuntimeAiSettings => Set<RuntimeAiSetting>();
    public DbSet<InstagramPostDraft> InstagramPostDrafts => Set<InstagramPostDraft>();
    public DbSet<UserSocialConnection> UserSocialConnections => Set<UserSocialConnection>();
    public DbSet<UserUsageReservation> UserUsageReservations => Set<UserUsageReservation>();
    public DbSet<OAuthFlowState> OAuthFlowStates => Set<OAuthFlowState>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationUser>(user =>
        {
            user.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            user.Property(x => x.PreferredPublishingProvider).HasMaxLength(20).HasDefaultValue("Buffer").IsRequired();
            user.Property(x => x.IsActive).HasDefaultValue(true);
            user.Property(x => x.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        });

        ConfigureOwned(modelBuilder.Entity<GeneratedImage>(), "GeneratedImages");
        var image = modelBuilder.Entity<GeneratedImage>();
        image.Property(x => x.Name).HasMaxLength(120).IsRequired();
        image.Property(x => x.Category).HasMaxLength(80).IsRequired();
        image.Property(x => x.Prompt).HasMaxLength(2000).IsRequired();
        image.Property(x => x.FileName).HasMaxLength(80).IsRequired();
        image.Property(x => x.ContentType).HasMaxLength(32).IsRequired();
        image.Property(x => x.Model).HasMaxLength(120).IsRequired();
        image.HasIndex(x => x.CreatedAtUtc);
        image.HasIndex(x => new { x.UserId, x.Category });
        image.HasIndex(x => x.FileName).IsUnique();

        ConfigureOwned(modelBuilder.Entity<GeneratedVideo>(), "GeneratedVideos");
        var video = modelBuilder.Entity<GeneratedVideo>();
        video.Property(x => x.Name).HasMaxLength(120).IsRequired();
        video.Property(x => x.Category).HasMaxLength(80).IsRequired();
        video.Property(x => x.Prompt).HasMaxLength(2000).IsRequired();
        video.Property(x => x.FileName).HasMaxLength(80).IsRequired();
        video.Property(x => x.ContentType).HasMaxLength(32).IsRequired();
        video.Property(x => x.Model).HasMaxLength(120).IsRequired();
        video.Property(x => x.Resolution).HasMaxLength(16).IsRequired();
        video.Property(x => x.AspectRatio).HasMaxLength(8).IsRequired();
        video.HasIndex(x => x.CreatedAtUtc);
        video.HasIndex(x => new { x.UserId, x.Category });
        video.HasIndex(x => x.FileName).IsUnique();

        ConfigureOwned(modelBuilder.Entity<Mannequin>(), "Mannequins");
        var mannequin = modelBuilder.Entity<Mannequin>();
        mannequin.Property(x => x.Name).HasMaxLength(120).IsRequired();
        mannequin.Property(x => x.FileName).HasMaxLength(80).IsRequired();
        mannequin.Property(x => x.ContentType).HasMaxLength(32).IsRequired();
        mannequin.HasIndex(x => x.CreatedAtUtc);
        mannequin.HasIndex(x => x.FileName).IsUnique();

        var runtimeSettings = modelBuilder.Entity<RuntimeAiSetting>();
        runtimeSettings.ToTable("RuntimeAiSettings");
        runtimeSettings.HasKey(x => x.Id);
        runtimeSettings.Property(x => x.Id).UseIdentityColumn();
        runtimeSettings.Property(x => x.ImageProvider).HasMaxLength(20).IsRequired();
        runtimeSettings.Property(x => x.ImageModel).HasMaxLength(120).IsRequired();
        runtimeSettings.Property(x => x.VideoProvider).HasMaxLength(20).IsRequired();
        runtimeSettings.Property(x => x.VideoModel).HasMaxLength(120).IsRequired();
        runtimeSettings.Property(x => x.PromptProvider).HasMaxLength(20).IsRequired();
        runtimeSettings.Property(x => x.PromptModel).HasMaxLength(120).IsRequired();
        runtimeSettings.Property(x => x.PromptBaseUrl).HasMaxLength(500);
        runtimeSettings.Property(x => x.ImageBaseUrl).HasMaxLength(500);
        runtimeSettings.Property(x => x.VideoBaseUrl).HasMaxLength(500);
        runtimeSettings.Property(x => x.CloudflareAccountId).HasMaxLength(120);
        runtimeSettings.Property(x => x.InstagramLoginType).HasMaxLength(20).IsRequired();
        runtimeSettings.Property(x => x.InstagramUserId).HasMaxLength(120);
        runtimeSettings.Property(x => x.InstagramApiVersion).HasMaxLength(20).IsRequired();
        runtimeSettings.Property(x => x.InstagramPublicBaseUrl).HasMaxLength(500);
        runtimeSettings.Property(x => x.InstagramProvider).HasMaxLength(20).IsRequired();
        runtimeSettings.Property(x => x.BufferOrganizationId).HasMaxLength(120);
        runtimeSettings.Property(x => x.BufferChannelId).HasMaxLength(120);
        runtimeSettings.Property(x => x.BufferChannelName).HasMaxLength(200);
        runtimeSettings.HasIndex(x => x.UpdatedAtUtc);

        ConfigureOwned(modelBuilder.Entity<InstagramPostDraft>(), "InstagramPostDrafts");
        var instagramDraft = modelBuilder.Entity<InstagramPostDraft>();
        instagramDraft.Property(x => x.Category).HasMaxLength(80).IsRequired();
        instagramDraft.Property(x => x.Product).HasMaxLength(120).IsRequired();
        instagramDraft.Property(x => x.CaptionPackageJson).IsRequired();
        instagramDraft.Property(x => x.ImageFileNamesJson).IsRequired();
        instagramDraft.Property(x => x.InstagramMediaId).HasMaxLength(120);
        instagramDraft.HasIndex(x => new { x.UserId, x.CreatedAtUtc });

        var social = modelBuilder.Entity<UserSocialConnection>();
        social.ToTable("UserSocialConnections");
        social.HasKey(x => x.Id);
        social.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        social.Property(x => x.Provider).HasMaxLength(20).IsRequired();
        social.Property(x => x.ExternalAccountId).HasMaxLength(160);
        social.Property(x => x.AccountName).HasMaxLength(200);
        social.Property(x => x.OrganizationId).HasMaxLength(120);
        social.Property(x => x.ChannelId).HasMaxLength(120);
        social.Property(x => x.ChannelName).HasMaxLength(200);
        social.Property(x => x.LoginType).HasMaxLength(20);
        social.Property(x => x.ApiVersion).HasMaxLength(20);
        social.Property(x => x.PublicBaseUrl).HasMaxLength(500);
        social.Property(x => x.Status).HasMaxLength(30).IsRequired();
        social.HasIndex(x => new { x.UserId, x.Provider }).IsUnique();
        social.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        social.HasQueryFilter(x => CurrentUserId != null && x.UserId == CurrentUserId);

        var usage = modelBuilder.Entity<UserUsageReservation>();
        usage.ToTable("UserUsageReservations");
        usage.HasKey(x => x.Id);
        usage.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        usage.Property(x => x.Operation).HasMaxLength(30).IsRequired();
        usage.Property(x => x.Status).HasMaxLength(20).IsRequired();
        usage.HasIndex(x => new { x.UserId, x.UsageDateUtc, x.Operation, x.Status });
        usage.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        usage.HasQueryFilter(x => CurrentUserId != null && x.UserId == CurrentUserId);

        var oauthState = modelBuilder.Entity<OAuthFlowState>();
        oauthState.ToTable("OAuthFlowStates");
        oauthState.HasKey(x => x.Id);
        oauthState.Property(x => x.StateHash).HasMaxLength(64).IsRequired();
        oauthState.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        oauthState.Property(x => x.Provider).HasMaxLength(20).IsRequired();
        oauthState.HasIndex(x => x.StateHash).IsUnique();
        oauthState.HasIndex(x => new { x.UserId, x.Provider, x.ExpiresAtUtc });
        oauthState.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        oauthState.HasQueryFilter(x => CurrentUserId != null && x.UserId == CurrentUserId);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        SetOwnerIds();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        SetOwnerIds();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ConfigureOwned<TEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<TEntity> entity, string table)
        where TEntity : class
    {
        entity.ToTable(table);
        entity.HasKey("Id");
        entity.Property<string?>("UserId").HasMaxLength(450);
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Restrict);
        entity.HasQueryFilter(BuildOwnerFilter<TEntity>());
    }

    private System.Linq.Expressions.Expression<Func<TEntity, bool>> BuildOwnerFilter<TEntity>() where TEntity : class
    {
        var entity = System.Linq.Expressions.Expression.Parameter(typeof(TEntity), "entity");
        var property = System.Linq.Expressions.Expression.Property(entity, "UserId");
        var currentId = System.Linq.Expressions.Expression.Property(
            System.Linq.Expressions.Expression.Constant(this), nameof(CurrentUserId));
        var notNull = System.Linq.Expressions.Expression.NotEqual(currentId, System.Linq.Expressions.Expression.Constant(null, typeof(string)));
        var equals = System.Linq.Expressions.Expression.Equal(property, currentId);
        return System.Linq.Expressions.Expression.Lambda<Func<TEntity, bool>>(
            System.Linq.Expressions.Expression.AndAlso(notNull, equals), entity);
    }

    private void SetOwnerIds()
    {
        foreach (var entry in ChangeTracker.Entries().Where(x => x.State == EntityState.Added))
        {
            var property = entry.Properties.FirstOrDefault(p => p.Metadata.Name == "UserId");
            if (property is null || entry.Entity is not (GeneratedImage or GeneratedVideo or Mannequin or InstagramPostDraft))
                continue;
            if (string.IsNullOrWhiteSpace(CurrentUserId))
                throw new InvalidOperationException("A signed-in user is required to create personal media or drafts.");
            property.CurrentValue = CurrentUserId;
        }
    }
}
