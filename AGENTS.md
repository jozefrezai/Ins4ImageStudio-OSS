# Instructions for coding agents

## Project and scope
- Ins4ImageStudio is an ASP.NET Core/.NET 10 Razor Pages and API application for product-image planning, private media, captions, and publishing.
- Read [aboutme.md](aboutme.md) for the architecture map and safe development workflow. Follow a closer AGENTS.md if one applies.
- Keep changes small, update tests and docs with behavior changes, and use synthetic samples only.

## Checks
- Build: dotnet build Ins4ImageStudio.csproj -c Release
- Test: dotnet test Tests/Ins4ImageStudio.Tests/Ins4ImageStudio.Tests.csproj -c Release
- These checks must not require a live account, SQL Server, or paid provider. Use the Mock provider and stubbed responses for provider work.

## Boundaries
- Require per-user ownership for database/media operations. Keep private media and Data Protection keys outside wwwroot.
- Never commit secrets, account data, customer data, or publishing history. Do not send live requests, deploy, or connect a social account in contributor checks.
- Public CI only builds, tests, and analyzes source. Do not add production deployment credentials to this repository.
- When architecture, configuration, commands, or release requirements change, update aboutme.md, relevant docs, and CHANGELOG.md in the same change.
