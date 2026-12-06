# Configuration

`.env.example` documents non-secret local placeholders. Production configuration must be supplied by the host's secret store or environment variables.

| Setting | Purpose |
| --- | --- |
| `ConnectionStrings__DefaultConnection` | SQL Server connection string |
| `DataProtection__KeysPath` | Persistent private key-ring path |
| `PrivateStorage__RootPath` | Persistent private media root, outside `wwwroot` |
| `Cloudflare__AccountId`, `Cloudflare__ApiToken` | Cloudflare integration credentials |
| `Smtp__*` | Optional password-recovery mail configuration |

Provider and publishing credentials can also be administered in the authenticated Admin settings interface. Never expose these values in browser code, issues, or logs.
