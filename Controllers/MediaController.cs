using Ins4ImageStudio.Data;
using Ins4ImageStudio.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ins4ImageStudio.Controllers;

[ApiController]
[Route("api/media")]
[Authorize]
public sealed class MediaController(
    ImageStudioDbContext db,
    ICurrentUser currentUser,
    IPrivateMediaStorage storage,
    IMediaShareLinks shareLinks) : ControllerBase
{
    [HttpGet("{area}/{fileName}")]
    public async Task<IActionResult> Get(string area, string fileName, CancellationToken cancellationToken)
    {
        var match = await FindOwnedFileAsync(area, fileName, cancellationToken);
        if (match is null) return NotFound();
        var path = storage.GetPath(currentUser.UserId!, area, fileName);
        return System.IO.File.Exists(path)
            ? PhysicalFile(path, match.Value.ContentType, enableRangeProcessing: area == "videos")
            : NotFound();
    }

    [HttpGet("share/{token}")]
    [AllowAnonymous]
    public async Task<IActionResult> Shared(string token, CancellationToken cancellationToken)
    {
        try
        {
            var payload = shareLinks.Validate(token);
            if (payload is null) return NotFound();
            var match = await FindOwnedFileAsync(payload.Area, payload.FileName, cancellationToken, payload.UserId);
            if (match is null) return NotFound();
            var path = storage.GetPath(payload.UserId, payload.Area, payload.FileName);
            return System.IO.File.Exists(path)
                ? PhysicalFile(path, match.Value.ContentType, enableRangeProcessing: payload.Area == "videos")
                : NotFound();
        }
        catch (UnauthorizedAccessException) { return NotFound(); }
    }

    private async Task<(string ContentType, string UserId)?> FindOwnedFileAsync(
        string area, string fileName, CancellationToken cancellationToken, string? userIdOverride = null)
    {
        var safeName = Path.GetFileName(fileName);
        if (safeName != fileName || string.IsNullOrWhiteSpace(safeName)) return null;
        switch (area)
        {
            case "images":
                var imageQuery = db.GeneratedImages.AsNoTracking();
                if (userIdOverride is not null) imageQuery = imageQuery.IgnoreQueryFilters();
                var image = await imageQuery.FirstOrDefaultAsync(
                    x => x.FileName == safeName && (userIdOverride == null || x.UserId == userIdOverride), cancellationToken);
                return image is null ? null : (image.ContentType, image.UserId!);
            case "videos":
                var videoQuery = db.GeneratedVideos.AsNoTracking();
                if (userIdOverride is not null) videoQuery = videoQuery.IgnoreQueryFilters();
                var video = await videoQuery.FirstOrDefaultAsync(
                    x => x.FileName == safeName && (userIdOverride == null || x.UserId == userIdOverride), cancellationToken);
                return video is null ? null : (video.ContentType, video.UserId!);
            case "mannequins":
                var mannequinQuery = db.Mannequins.AsNoTracking();
                if (userIdOverride is not null) mannequinQuery = mannequinQuery.IgnoreQueryFilters();
                var mannequin = await mannequinQuery.FirstOrDefaultAsync(
                    x => x.FileName == safeName && (userIdOverride == null || x.UserId == userIdOverride), cancellationToken);
                return mannequin is null ? null : (mannequin.ContentType, mannequin.UserId!);
            case "publish":
                var draftQuery = db.InstagramPostDrafts.AsNoTracking();
                if (userIdOverride is not null) draftQuery = draftQuery.IgnoreQueryFilters();
                if (!Guid.TryParseExact(safeName[..Math.Min(32, safeName.Length)], "N", out var draftId)) return null;
                var draft = await draftQuery.FirstOrDefaultAsync(x => x.Id == draftId
                    && (userIdOverride == null || x.UserId == userIdOverride), cancellationToken);
                if (draft is null || draft.UserId is null || !safeName.StartsWith(draftId.ToString("N") + "-", StringComparison.Ordinal)) return null;
                return ("image/jpeg", draft.UserId);
            default:
                return null;
        }
    }
}
