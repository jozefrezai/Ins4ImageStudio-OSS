---
name: secure-change
description: Review changes affecting authorization, identity, OAuth, or private storage.
---

# Secure change

Before editing authorization, identity, media, OAuth, storage, or configuration code, trace the request's user identity and ownership checks. Keep media outside `wwwroot`, validate paths with canonical paths, never log credentials, and add a negative test for bypass attempts.
