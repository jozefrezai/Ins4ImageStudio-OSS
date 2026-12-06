# Public data policy

This repository must contain only source code, synthetic test fixtures, and documentation that may be shared publicly.

## Never commit

- Customer, employee, or account data
- Product photos, generated media, captions, drafts, or publishing history from real work
- API keys, OAuth tokens, passwords, connection strings with credentials, Data Protection key rings, or deployment secrets
- Private hostnames, private IP addresses, internal URLs, or proprietary documents

## Removed repository data

The former `database/content-snapshot/` and `wwwroot/instagram-publish/` files were removed because their provenance and public redistribution rights could not be established confidently. They are ignored going forward.

## Safe fixtures

Tests should create data in memory or use clearly synthetic labels such as `Example product`. Never use customer media as a fixture. Provider tests must use mocked HTTP responses and placeholder credentials.

## Review rule

If a maintainer cannot confidently establish that data is safe to publish, it must stay out of the repository. Review staged files and run a secret scan before every release.
