# Ins4ImageStudio

**From product identity to publish-ready content.**

Ins4ImageStudio is a self-hosted ASP.NET Core workflow for teams creating consistent product media. It takes a product brief and references through prompt planning, private media storage, captions, approval-ready drafts, and supported social publishing.

## What it does

- Plans coordinated product-image prompts with optional style, mannequin, location, and model references.
- Generates or imports image and video assets through configurable providers.
- Keeps media, drafts, OAuth connections, and usage data isolated per signed-in user.
- Prepares Persian, English, and Arabic Instagram captions and supports Meta/Buffer publishing flows.
- Lets administrators configure provider, quota, and OAuth settings without committing secrets.

## Quick start

Prerequisites: .NET 10 SDK and SQL Server/LocalDB.

```powershell
$env:ConnectionStrings__DefaultConnection = 'Server=(localdb)\MSSQLLocalDB;Database=Ins4ImageStudio;Trusted_Connection=True;TrustServerCertificate=True'
dotnet run --project .\Ins4ImageStudio.csproj -- --migrate
dotnet run --project .\Ins4ImageStudio.csproj
```

Create the first administrator interactively when you have terminal access:

```powershell
dotnet run --project .\Ins4ImageStudio.csproj -- --create-admin
```

Do not put a default password, tokens, or connection string in source control. See [configuration](docs/configuration.md), [development](docs/development.md), and [deployment](docs/deployment.md) before exposing a deployment to users.

## Checks

```powershell
dotnet build --configuration Release
dotnet test .\Tests\Ins4ImageStudio.Tests\Ins4ImageStudio.Tests.csproj --configuration Release

```

## Project resources

- [Project guide for maintainers and coding agents](aboutme.md)

- [Architecture](ARCHITECTURE.md) · [Roadmap](ROADMAP.md) · [Changelog](CHANGELOG.md)
- [Contributing](CONTRIBUTING.md) · [Security](SECURITY.md) · [Code of Conduct](CODE_OF_CONDUCT.md)
- [Public-data policy](docs/public-data-policy.md) · [Provider development](docs/provider-development.md) · [API overview](docs/api.md)

## Scope and status

This is a work-in-progress product workflow, not a guarantee that every AI provider or social network is configured or available. Live generation and publishing require server-side credentials and relevant third-party permissions. No Docker support is claimed yet; deployment instructions target a conventional .NET host.

## License

Licensed under the [Apache License 2.0](LICENSE).
