(() => {
  const imageProvider = document.querySelector("#image-provider");
  const imageModel = document.querySelector("#image-model");
  const videoProvider = document.querySelector("#video-provider");
  const videoModel = document.querySelector("#video-model");
  const promptProvider = document.querySelector("#prompt-provider");
  const promptModel = document.querySelector("#prompt-model");
  const promptBaseUrl = document.querySelector("#prompt-base-url");

  const imageDefaults = {
    Cloudflare: "@cf/black-forest-labs/flux-2-klein-4b",
    OpenAI: "gpt-image-2.5-sunburst",
    Google: "gemini-nano-banana-2.1",
    "OpenAI-Compatible": "image-model-name"
  };
  const videoDefaults = {
    Cloudflare: "xai/grok-imagine-video",
    Google: "gemini-omni-1.1-flash"
  };
  const promptDefaults = {
    Cloudflare: "@cf/meta/llama-3.3-70b-instruct-fp8-fast",
    OpenAI: "gpt-6-astra",
    Google: "gemini-3.1-flash-lite",
    "OpenAI-Compatible": "deepseek-chat"
  };

  imageProvider.addEventListener("change", () => {
    imageModel.value = imageDefaults[imageProvider.value];
  });
  videoProvider.addEventListener("change", () => {
    videoModel.value = videoDefaults[videoProvider.value];
  });
  promptProvider.addEventListener("change", () => {
    promptModel.value = promptDefaults[promptProvider.value];
    const defaults = {
      Cloudflare: "https://api.cloudflare.com/client/v4",
      OpenAI: "https://api.openai.com/v1",
      Google: "https://generativelanguage.googleapis.com/v1beta",
      "OpenAI-Compatible": "https://api.deepseek.com/v1"
    };
    promptBaseUrl.value = defaults[promptProvider.value];
  });
})();
