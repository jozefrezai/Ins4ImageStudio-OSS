# Ins4ImageStudio project guide

Purpose: Self-host an ASP.NET Core workflow that turns product briefs and references into coordinated shot plans, media, and caption drafts. Live providers and social publishing are optional, require their own credentials, and are not needed for contributor tests.

| Area | Source |
| --- | --- |
| App startup, authentication, and configuration | Program.cs, appsettings.json |
| Web UI and HTTP API | Pages/, Controllers/, wwwroot/ |
| Provider integrations and prompt planning | Services/ |
| Models, persistence, and migrations | Models/, Data/ |
| Regression tests | Tests/Ins4ImageStudio.Tests/ |
| Pull request checks | .github/workflows/ci.yml, .github/workflows/security.yml |

Use the .NET 10 SDK. Run dotnet build Ins4ImageStudio.csproj -c Release and dotnet test Tests/Ins4ImageStudio.Tests/Ins4ImageStudio.Tests.csproj -c Release. For the interactive site, follow the SQL Server/LocalDB setup and use the Mock provider documented in README.md and docs/development.md. Do not use production settings.

Before release, verify tests and public fixture provenance, update CHANGELOG.md when behavior changes, and read docs/public-data-policy.md. Update this guide and the relevant setup or security docs in the same PR as any change to layout, configuration, checks, or release requirements. The public repository has no production deploy workflow.
