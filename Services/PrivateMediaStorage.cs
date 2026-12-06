using System.Security.Cryptography;

namespace Ins4ImageStudio.Services;

public interface IPrivateMediaStorage
{
    string GetPath(string userId, string area, string fileName);
    string CreateFileName(string extension);
    void Delete(string userId, string area, string fileName);
    Task MoveLegacyFileAsync(string userId, string area, string fileName, CancellationToken cancellationToken = default);
    Task CopyLegacyPublishFileAsync(string userId, Guid draftId, string legacyFileName, string privateFileName, CancellationToken cancellationToken = default);
}

public sealed class PrivateMediaStorage : IPrivateMediaStorage
{
    private readonly string _root;
    private readonly IWebHostEnvironment _environment;

    public PrivateMediaStorage(IConfiguration configuration, IWebHostEnvironment environment)
    {
        _environment = environment;
        _root = Path.GetFullPath(configuration["PrivateStorage:RootPath"]
            ?? Path.Combine(environment.ContentRootPath, ".app-data", "private-media"));
        var webRoot = Path.GetFullPath(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"));
        var webPrefix = webRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (_root.Equals(webRoot, StringComparison.OrdinalIgnoreCase) || _root.StartsWith(webPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Private media storage must be configured outside wwwroot.");
    }

    public string GetPath(string userId, string area, string fileName)
    {
        if (string.IsNullOrWhiteSpace(userId) || userId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("A valid user identifier is required.", nameof(userId));
        var safeArea = area switch
        {
            "images" or "videos" or "mannequins" or "publish" => area,
            _ => throw new ArgumentOutOfRangeException(nameof(area))
        };
        var safeName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeName) || safeName != fileName)
            throw new ArgumentException("A safe file name is required.", nameof(fileName));
        var path = Path.GetFullPath(Path.Combine(_root, userId, safeArea, safeName));
        var prefix = Path.GetFullPath(Path.Combine(_root, userId, safeArea)) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Media path escaped the private storage root.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }

    public string CreateFileName(string extension)
    {
        if (extension.Length is < 2 or > 8 || extension[0] != '.' || extension.Skip(1).Any(c => !char.IsAsciiLetterOrDigit(c)))
            throw new ArgumentException("Unsupported extension.", nameof(extension));
        return Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(20)) + extension.ToLowerInvariant();
    }

    public void Delete(string userId, string area, string fileName)
    {
        var path = GetPath(userId, area, fileName);
        if (File.Exists(path)) File.Delete(path);
    }

    public async Task MoveLegacyFileAsync(string userId, string area, string fileName, CancellationToken cancellationToken = default)
    {
        var target = GetPath(userId, area, fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (File.Exists(target)) return;
        var legacyRoot = Path.Combine(_environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot"), area switch
        {
            "images" => "generated-images",
            "videos" => "generated-videos",
            "mannequins" => "mannequins",
            _ => throw new ArgumentOutOfRangeException(nameof(area))
        });
        var source = Path.Combine(legacyRoot, Path.GetFileName(fileName));
        if (File.Exists(source))
            await using (var sourceStream = File.OpenRead(source))
            await using (var targetStream = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await sourceStream.CopyToAsync(targetStream, cancellationToken);
    }

    public async Task CopyLegacyPublishFileAsync(string userId, Guid draftId, string legacyFileName, string privateFileName, CancellationToken cancellationToken = default)
    {
        if (Path.GetFileName(legacyFileName) != legacyFileName || Path.GetFileName(privateFileName) != privateFileName)
            throw new ArgumentException("A safe publish file name is required.");
        var root = _environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
        var source = Path.Combine(root, "instagram-publish", draftId.ToString("N"), legacyFileName);
        var target = GetPath(userId, "publish", privateFileName);
        if (!File.Exists(source) || File.Exists(target)) return;
        await using var sourceStream = File.OpenRead(source);
        await using var targetStream = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await sourceStream.CopyToAsync(targetStream, cancellationToken);
    }
}
