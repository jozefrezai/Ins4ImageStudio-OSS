# Publishing provider development

Publishing currently routes through the Instagram publishing service with Meta and Buffer integrations. A new publishing integration must enforce draft ownership, validate target formats, avoid duplicate-post retries after ambiguous network failures, and keep OAuth tokens encrypted at rest.

Add a fake provider or HTTP test fixture for every provider flow; integration tests must not publish to real social accounts.
