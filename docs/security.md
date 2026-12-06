# Security design

The application uses ASP.NET Identity, an authenticated fallback policy, antiforgery validation for controller actions, owner-scoped EF query filters, encrypted runtime secrets, and private media storage outside `wwwroot`.

Threat boundaries still require operational care: configure HTTPS, least-privilege database and filesystem accounts, durable Data Protection keys, backups, secret rotation, and provider/OAuth redirect allowlists. See [SECURITY.md](../SECURITY.md) for reporting.
