# Security Policy

## Reporting a vulnerability

Do not open a public issue for a suspected vulnerability or exposed credential. Use GitHub's private vulnerability reporting for this repository. If it is unavailable, contact the repository owner privately through GitHub.

Include affected version/commit, reproduction steps, impact, and any proposed mitigation. Maintainers will acknowledge reports, investigate privately, and coordinate a fix before public disclosure when practical.

## Operational guidance

Keep database connection strings, API keys, OAuth secrets, Data Protection keys, and private media outside source control and `wwwroot`. Enable HTTPS in production and use a persistent private storage location.
