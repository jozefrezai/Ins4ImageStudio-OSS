---
name: provider-integration
description: Implement or update providers using mocked responses and no live secrets.
---

# Provider integration

Use a typed boundary, cancellation tokens, explicit HTTP timeouts, response/content-type validation, and redacted errors. Provider work must be testable with a fake HTTP handler and must not require a paid credential in CI.
