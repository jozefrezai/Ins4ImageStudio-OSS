---
name: release-check
description: Verify build, automated tests, and public-data boundaries before proposing an Ins4ImageStudio release.
---

# Release check

1. Run the exact Release build and test commands in AGENTS.md with no live credentials.
2. Review changed and staged files against docs/public-data-policy.md; report any unresolved provenance or sensitive-data risk before release.
3. Update CHANGELOG.md and aboutme.md when behavior, configuration, checks, or release requirements change. Do not push or deploy without authorization.
