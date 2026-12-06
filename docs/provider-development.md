# AI provider development

Providers are selected through runtime settings. Image generation implements `IImageGenerationService`; text planning implements `IImagePromptPlanningService`; video generation implements `IVideoGenerationService`.

New integrations must validate responses and content types, enforce timeouts and size limits, avoid logging secrets or prompts containing sensitive content, and surface actionable provider failures. Add contract tests using fake HTTP handlers rather than paid credentials.
