using Ins4ImageStudio.Data;
using Ins4ImageStudio.Models;
using Ins4ImageStudio.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

namespace Ins4ImageStudio.Tests;

public sealed class OwnerIsolationTests
{
    [Fact]
    public async Task Each_user_can_only_query_and_edit_their_own_media()
    {
        var root = new InMemoryDatabaseRoot();
        var database = "owner-isolation-" + Guid.NewGuid().ToString("N");
        var firstUser = "user-a";
        var secondUser = "user-b";

        await using (var first = Create(database, root, firstUser))
        {
            await first.Database.EnsureCreatedAsync();
            first.GeneratedImages.Add(Image("first.jpg", "First user's product"));
            await first.SaveChangesAsync();
        }
        await using (var second = Create(database, root, secondUser))
        {
            second.GeneratedImages.Add(Image("second.jpg", "Second user's product"));
            await second.SaveChangesAsync();
            Assert.Equal("Second user's product", (await second.GeneratedImages.SingleAsync()).Name);
            Assert.Empty(await second.GeneratedImages.Where(x => x.FileName == "first.jpg").ToListAsync());
        }

        await using (var first = Create(database, root, firstUser))
        {
            Assert.Equal("First user's product", (await first.GeneratedImages.SingleAsync()).Name);
            var stolen = await first.GeneratedImages.SingleOrDefaultAsync(x => x.FileName == "second.jpg");
            Assert.Null(stolen);
        }
    }

    [Fact]
    public async Task New_personal_media_requires_an_authenticated_owner()
    {
        var options = new DbContextOptionsBuilder<ImageStudioDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var db = new ImageStudioDbContext(options, new TestCurrentUser(null));
        await db.GeneratedImages.AddAsync(Image("orphan.jpg", "orphan"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private static ImageStudioDbContext Create(string name, InMemoryDatabaseRoot root, string userId) =>
        new(new DbContextOptionsBuilder<ImageStudioDbContext>().UseInMemoryDatabase(name, root).Options,
            new TestCurrentUser(userId));

    private static GeneratedImage Image(string fileName, string name) => new()
    {
        Id = Guid.NewGuid(), Name = name, Category = "Accessories", Prompt = "test prompt", FileName = fileName,
        ContentType = "image/jpeg", Model = "test", Width = 1080, Height = 1350,
        FileSizeBytes = 100, CreatedAtUtc = DateTime.UtcNow
    };

    private sealed class TestCurrentUser(string? userId) : ICurrentUser
    {
        public string? UserId => userId;
        public string? UserName => userId;
        public bool IsAuthenticated => userId is not null;
        public bool IsAdmin => false;
    }
}
