# Contributing

Open an issue before substantial changes so maintainers and contributors can agree on scope. Keep changes focused, add a regression test when behavior changes, and describe user-visible effects and security implications in the pull request.

1. Install the .NET 10 SDK. SQL Server or LocalDB is needed only for running the interactive site locally.
2. From the repository root, run dotnet build Ins4ImageStudio.csproj -c Release.
3. Run dotnet test Tests/Ins4ImageStudio.Tests/Ins4ImageStudio.Tests.csproj -c Release.
4. To run the application without provider credentials, follow docs/development.md and use Mock. Use synthetic data only.

Report security problems privately as described in SECURITY.md. Contributions are accepted under the Apache-2.0 license.
