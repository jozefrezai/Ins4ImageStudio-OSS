# API overview

All API routes require an authenticated user. Browser state-changing requests require the antiforgery token in `RequestVerificationToken`.

Key route groups: `/api/images` plans and generates owned images, `/api/videos` generates owned video, `/api/library` imports and lists owned media, `/api/instagram-posts` creates and publishes owned drafts, and `/api/media` serves authorized private media. See controller code for request contracts; API stability is not yet versioned.
