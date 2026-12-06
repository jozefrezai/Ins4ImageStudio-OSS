using Ins4ImageStudio.Models;
using Ins4ImageStudio.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ins4ImageStudio.Data;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ImageStudioDbContext>
{
    public ImageStudioDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ImageStudioDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=Ins4ImageStudioDesignTime;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new ImageStudioDbContext(options, new DesignTimeCurrentUser());
    }

    private sealed class DesignTimeCurrentUser : ICurrentUser
    {
        public string? UserId => null;
        public string? UserName => null;
        public bool IsAuthenticated => false;
        public bool IsAdmin => false;
    }
}
