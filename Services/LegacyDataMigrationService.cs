using Ins4ImageStudio.Data;
using Ins4ImageStudio.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Ins4ImageStudio.Services;

public interface ILegacyDataMigrationService
{
    Task AssignToAsync(string userId, CancellationToken cancellationToken = default);
}

public sealed class LegacyDataMigrationService(
    ImageStudioDbContext db,
    IPrivateMediaStorage storage,
    IUserSocialConnectionsService socialConnections) : ILegacyDataMigrationService
{
    public async Task AssignToAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (!await db.Users.AnyAsync(x => x.Id == userId, cancellationToken))
            throw new InvalidOperationException("The selected migration owner was not found.");

        // Copy first. Old files are preserved until an operator verifies the migration.
        var images = await db.GeneratedImages.IgnoreQueryFilters().Where(x => x.UserId == null)
            .Select(x => new { x.FileName }).ToListAsync(cancellationToken);
        foreach (var item in images)
            await storage.MoveLegacyFileAsync(userId, "images", item.FileName, cancellationToken);
        var videos = await db.GeneratedVideos.IgnoreQueryFilters().Where(x => x.UserId == null)
            .Select(x => new { x.FileName }).ToListAsync(cancellationToken);
        foreach (var item in videos)
            await storage.MoveLegacyFileAsync(userId, "videos", item.FileName, cancellationToken);
        var mannequins = await db.Mannequins.IgnoreQueryFilters().Where(x => x.UserId == null)
            .Select(x => new { x.FileName }).ToListAsync(cancellationToken);
        foreach (var item in mannequins)
            await storage.MoveLegacyFileAsync(userId, "mannequins", item.FileName, cancellationToken);

        await db.GeneratedImages.IgnoreQueryFilters().Where(x => x.UserId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UserId, userId), cancellationToken);
        await db.GeneratedVideos.IgnoreQueryFilters().Where(x => x.UserId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UserId, userId), cancellationToken);
        await db.Mannequins.IgnoreQueryFilters().Where(x => x.UserId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UserId, userId), cancellationToken);
        var drafts = await db.InstagramPostDrafts.IgnoreQueryFilters().Where(x => x.UserId == null).ToListAsync(cancellationToken);
        foreach (var draft in drafts)
        {
            try
            {
                var oldNames = JsonSerializer.Deserialize<string[]>(draft.ImageFileNamesJson) ?? [];
                if (oldNames.Length is >= 1 and <= 20)
                {
                    var newNames = new string[oldNames.Length];
                    var copiedAll = true;
                    for (var index = 0; index < oldNames.Length; index++)
                    {
                        var oldName = Path.GetFileName(oldNames[index]);
                        var newName = $"{draft.Id:N}-{index + 1}.jpg";
                        await storage.CopyLegacyPublishFileAsync(userId, draft.Id, oldName, newName, cancellationToken);
                        if (!File.Exists(storage.GetPath(userId, "publish", newName))) copiedAll = false;
                        newNames[index] = newName;
                    }
                    if (copiedAll) draft.ImageFileNamesJson = JsonSerializer.Serialize(newNames, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                }
            }
            catch (JsonException) { /* Preserve malformed legacy metadata without rewriting it. */ }
            draft.UserId = userId;
        }
        await db.SaveChangesAsync(cancellationToken);
        await socialConnections.ImportLegacyConnectionAsync(userId, cancellationToken);
    }
}

public static class LegacyDataBootstrap
{
    public static async Task AssignAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ImageStudioDbContext>();
        Console.Write("Username that will own all existing media and drafts: ");
        var username = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(username)) throw new InvalidOperationException("A username is required.");
        var user = await db.Users.SingleOrDefaultAsync(x => x.UserName == username);
        if (user is null) throw new InvalidOperationException("The selected user was not found.");
        Console.WriteLine("Legacy records will be assigned to this one account. Old public files will be preserved.");
        Console.Write("Type ASSIGN to continue: ");
        if (!string.Equals(Console.ReadLine(), "ASSIGN", StringComparison.Ordinal))
            throw new InvalidOperationException("Legacy assignment was cancelled.");
        await scope.ServiceProvider.GetRequiredService<ILegacyDataMigrationService>().AssignToAsync(user.Id);
        Console.WriteLine("Legacy records were assigned. Verify the account before removing old public files.");
    }
}
