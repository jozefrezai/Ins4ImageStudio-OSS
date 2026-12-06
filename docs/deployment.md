# Self-hosting

Deploy on a host with .NET 10, SQL Server, HTTPS, persistent private storage, and a persistent Data Protection key directory. Set configuration through the host's secret facility; back up the database and both private directories; run migrations deliberately. Verify sign-in and the Mock provider in a staging environment before enabling any live providers.

This public repository intentionally does not deploy to a hosted instance. If you add a deployment workflow to your own fork, keep credentials in a protected environment and never deploy from untrusted pull requests or forks.
