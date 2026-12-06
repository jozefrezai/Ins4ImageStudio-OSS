# Development

Install .NET 10 and SQL Server LocalDB (or configure SQL Server). Set `ConnectionStrings__DefaultConnection`, then initialize a local database with:

```powershell
dotnet run --project .\Ins4ImageStudio.csproj -- --migrate
dotnet run --project .\Ins4ImageStudio.csproj
```

Run checks before proposing changes:

```powershell
dotnet build --configuration Release
dotnet test .\Tests\Ins4ImageStudio.Tests\Ins4ImageStudio.Tests.csproj --configuration Release

```

Fresh databases default the image and prompt provider to `Mock`, which produces a valid placeholder image and deterministic workflow prompts without any network call or paid credential. Configure a real provider in Admin settings for creative output. Video generation and social publishing have no mock mode and remain disabled until configured. The application intentionally does not create a public default administrator account.
