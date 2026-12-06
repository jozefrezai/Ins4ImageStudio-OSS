(() => {
  const form = document.querySelector("#video-generate-form");
  const promptInput = document.querySelector("#video-prompt");
  const videoName = document.querySelector("#video-name");
  const videoCategory = document.querySelector("#video-category");
  const duration = document.querySelector("#video-duration");
  const resolution = document.querySelector("#video-resolution");
  const aspectRatio = document.querySelector("#video-aspect-ratio");
  const mannequinSelect = document.querySelector("#mannequin-select");
  const costEstimate = document.querySelector("#video-cost-estimate");
  const costDescription = document.querySelector("#video-cost-description");
  const confirmPaid = document.querySelector("#confirm-paid-video");
  const button = document.querySelector("#video-generate-button");
  const buttonLabel = button?.querySelector(".button-label");
  const buttonDefaultText = buttonLabel?.textContent || "ساخت فیلم";
  const useExistingMedia = document.querySelector("#use-existing-video-media");
  const generationOptions = document.querySelector("#video-generation-options");
  const existingMediaNote = document.querySelector("#existing-video-media-note");
  const status = document.querySelector("#video-status-message");
  const previewEmpty = document.querySelector("#video-preview-empty");
  const previewResult = document.querySelector("#video-preview-result");
  const previewPlayer = document.querySelector("#video-preview-player");
  const previewCaption = document.querySelector("#video-preview-caption");
  const gallery = document.querySelector("#video-gallery");
  const galleryCount = document.querySelector("#video-gallery-count");
  const galleryBack = document.querySelector("#video-gallery-back");
  const galleryBreadcrumb = document.querySelector("#video-gallery-breadcrumb");
  const galleryState = { videos: [], categories: [], category: null, product: null };
  const provider = form.dataset.provider;

  const formatDate = value => new Intl.DateTimeFormat("fa-IR", {
    dateStyle: "medium",
    timeStyle: "short"
  }).format(new Date(value));

  const formatUsd = value => new Intl.NumberFormat("en-US", {
    style: "currency",
    currency: "USD",
    maximumFractionDigits: 2
  }).format(value);

  const updateCostEstimate = () => {
    const seconds = Number(duration.value);
    const pricePerSecond = provider === "Cloudflare"
      ? (resolution.value === "720p" ? 0.07 : resolution.value === "480p" ? 0.05 : null)
      : (resolution.value === "720p" ? 0.10 : null);
    costDescription.textContent = provider === "Cloudflare"
      ? "Cloudflare: حدود ۰٫۰۵ دلار برای ۴۸۰p یا ۰٫۰۷ دلار برای ۷۲۰p به‌ازای هر ثانیه."
      : "Google Omni: در ۷۲۰p حدود ۰٫۱۰ دلار به‌ازای هر ثانیه؛ قیمت وضوح‌های دیگر را در صفحهٔ رسمی بررسی کن.";
    costEstimate.textContent = pricePerSecond === null
      ? "برای این کیفیت برآوردی نمایش داده نمی‌شود؛ قیمت جاری را پیش از ساخت بررسی کن."
      : `برآورد تقریبی: ${formatUsd(seconds * pricePerSecond)} برای ${seconds} ثانیه؛ مبلغ نهایی را در حساب ${provider} بررسی کن.`;
  };

  const updatePreviewRatio = () => {
    const isPortrait = aspectRatio.value === "9:16";
    const ratio = aspectRatio.value.replace(":", " / ");
    previewPlayer.style.aspectRatio = ratio;
    previewPlayer.style.width = isPortrait ? "min(100%, 360px)" : "100%";
    previewPlayer.style.marginInline = "auto";
  };

  const setStatus = (message, type) => {
    status.textContent = message;
    status.className = "status-message" + (type ? " is-" + type : "");
  };

  const updateExistingMediaMode = () => {
    const useExisting = useExistingMedia.checked;
    generationOptions.hidden = useExisting;
    generationOptions.querySelectorAll("input, textarea, select").forEach(field => { field.disabled = useExisting; });
    existingMediaNote.hidden = !useExisting;
    button.querySelector(".button-label").textContent = "ساخت فیلم";
    button.hidden = useExisting;
  };

  useExistingMedia.addEventListener("change", updateExistingMediaMode);

  const updateMannequinPromptLimit = () => {
    promptInput.maxLength = mannequinSelect?.value ? 1750 : 2000;
  };
  window.addEventListener("mannequin:selection-changed", updateMannequinPromptLimit);
  updateMannequinPromptLimit();

  const createCaption = item => {
    const caption = document.createElement("div");
    caption.className = "image-card-caption";

    const heading = document.createElement("div");
    heading.className = "image-card-heading";
    const name = document.createElement("a");
    name.className = "video-file-name";
    name.href = item.url;
    name.target = "_blank";
    name.rel = "noopener noreferrer";
    name.textContent = item.name;
    const category = document.createElement("span");
    category.className = "image-category";
    category.textContent = item.category;
    heading.append(name, category);

    const prompt = document.createElement("p");
    prompt.textContent = item.prompt;
    const details = document.createElement("p");
    details.className = "video-card-details";
    details.textContent = `${item.durationSeconds} ثانیه · ${item.resolution} · ${item.aspectRatio}`;
    const time = document.createElement("time");
    time.dateTime = item.createdAtUtc;
    time.textContent = formatDate(item.createdAtUtc);
    caption.append(heading, prompt, details, time);
    return caption;
  };

  const renderGallery = videos => {
    galleryState.videos = videos;
    const categories = new Map();
    for (const video of videos) {
      if (!categories.has(video.category)) categories.set(video.category, new Map());
      const products = categories.get(video.category);
      if (!products.has(video.name)) products.set(video.name, []);
      products.get(video.name).push(video);
    }
    galleryState.categories = [...categories.entries()]
      .map(([name, products]) => ({
        name,
        products: [...products.entries()].map(([productName, items]) => ({ name: productName, videos: items }))
          .sort((a, b) => a.name.localeCompare(b.name, "fa")),
        count: [...products.values()].reduce((sum, items) => sum + items.length, 0)
      }))
      .sort((a, b) => a.name.localeCompare(b.name, "fa"));

    const category = galleryState.categories.find(item => item.name === galleryState.category?.name);
    const product = category?.products.find(item => item.name === galleryState.product?.name);
    if (category && product) { showVideoCategory(category); showVideoProduct(product); }
    else if (category) showVideoCategory(category);
    else showVideoRoot();
  };

  const showVideoRoot = () => {
    galleryState.category = null;
    galleryState.product = null;
    galleryBack.disabled = true;
    galleryBack.textContent = "در پوشهٔ اصلی هستی";
    galleryBreadcrumb.textContent = "همه دسته‌ها";
    galleryCount.textContent = `${galleryState.categories.length.toLocaleString("fa-IR")} دسته`;
    gallery.replaceChildren();
    if (!galleryState.categories.length) {
      const empty = document.createElement("p");
      empty.className = "gallery-empty";
      empty.textContent = "هنوز فیلمی نساخته‌ای.";
      gallery.append(empty);
      return;
    }

    for (const category of galleryState.categories) {
      const folder = document.createElement("button");
      folder.type = "button";
      folder.className = "folder-entry recent-folder-entry";
      const icon = document.createElement("span");
      icon.className = "folder-entry-icon";
      icon.setAttribute("aria-hidden", "true");
      icon.textContent = "📁";
      const name = document.createElement("strong");
      name.textContent = category.name;
      const details = document.createElement("span");
      details.textContent = `${category.products.length.toLocaleString("fa-IR")} محصول · ${category.count.toLocaleString("fa-IR")} فیلم`;
      folder.append(icon, name, details);
      folder.addEventListener("click", () => showVideoCategory(category));
      gallery.append(folder);
    }
  };

  const showVideoCategory = category => {
    galleryState.category = category;
    galleryState.product = null;
    galleryBack.disabled = false;
    galleryBack.textContent = "بازگشت";
    galleryBreadcrumb.textContent = category.name;
    galleryCount.textContent = `${category.products.length.toLocaleString("fa-IR")} محصول`;
    gallery.replaceChildren();
    for (const product of category.products) {
      const folder = document.createElement("button");
      folder.type = "button";
      folder.className = "folder-entry recent-folder-entry";
      const icon = document.createElement("span");
      icon.className = "folder-entry-icon";
      icon.setAttribute("aria-hidden", "true");
      icon.textContent = "📂";
      const name = document.createElement("strong");
      name.textContent = product.name;
      const details = document.createElement("span");
      details.textContent = `${product.videos.length.toLocaleString("fa-IR")} فیلم`;
      folder.append(icon, name, details);
      folder.addEventListener("click", () => showVideoProduct(product));
      gallery.append(folder);
    }
  };

  const showVideoProduct = product => {
    galleryState.product = product;
    galleryBack.disabled = false;
    galleryBack.textContent = "بازگشت";
    galleryBreadcrumb.textContent = `${galleryState.category.name} / ${product.name}`;
    galleryCount.textContent = `${product.videos.length.toLocaleString("fa-IR")} فیلم`;
    gallery.replaceChildren();
    const grid = document.createElement("div");
    grid.className = "gallery-grid video-gallery-grid";
    product.videos.forEach(item => {
      const card = document.createElement("article");
      card.className = "image-card video-card";
      const player = document.createElement("video");
      player.src = item.url;
      player.controls = true;
      player.playsInline = true;
      player.preload = "metadata";
      player.style.aspectRatio = item.aspectRatio.replace(":", " / ");
      player.setAttribute("aria-label", item.name);
      card.append(player, createCaption(item));
      grid.append(card);
    });
    gallery.append(grid);
  };

  const loadGallery = async () => {
    const response = await fetch("/api/videos", { headers: { Accept: "application/json" } });
    if (!response.ok) throw new Error("گرفتن فهرست فیلم‌ها ناموفق بود.");
    renderGallery(await response.json());
  };

  galleryBack.addEventListener("click", () => galleryState.product
    ? showVideoCategory(galleryState.category)
    : showVideoRoot());

  window.addEventListener("media-library:refresh", () => loadGallery().catch(error => setStatus(error.message, "error")));
  window.addEventListener("media-library:updated", () => loadGallery().catch(error => setStatus(error.message, "error")));

  duration.addEventListener("change", updateCostEstimate);
  resolution.addEventListener("change", updateCostEstimate);
  aspectRatio.addEventListener("change", updatePreviewRatio);
  updateCostEstimate();
  updatePreviewRatio();

  form.addEventListener("submit", async event => {
    event.preventDefault();
    if (useExistingMedia.checked) {
      setStatus("ساخت ویدئو رد شد؛ هیچ درخواستی به مدل ارسال نشد. رسانه‌های ذخیره‌شده را در گام بعد انتخاب کن.", "success");
      window.imageStudioWizard?.unlockAndGo(5);
      return;
    }
    if (!form.reportValidity()) return;
    if (mannequinSelect?.value && promptInput.value.trim().length > 1750) {
      setStatus("برای افزودن دستور استفاده از مانکن، توضیح فیلم را به حداکثر ۱۷۵۰ نویسه کوتاه کن.", "error");
      return;
    }

    button.disabled = true;
    if (buttonLabel) buttonLabel.textContent = "در حال ساخت فیلم…";
    button.classList.add("is-loading");
    setStatus("در حال ساخت فیلم؛ ممکن است چند دقیقه زمان ببرد…", "");

    try {
      const response = await fetch("/api/videos/generate", {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify({
          prompt: promptInput.value.trim(),
          name: videoName.value.trim(),
          category: videoCategory.value.trim(),
          mannequinId: mannequinSelect?.value || null,
          durationSeconds: Number(duration.value),
          resolution: resolution.value,
          aspectRatio: aspectRatio.value,
          confirmPaidGeneration: confirmPaid.checked
        })
      });
      const responseText = await response.text();
      let result = {};
      try {
        result = responseText ? JSON.parse(responseText) : {};
      } catch {
        result = {};
      }
      if (!response.ok || !result.success) {
        throw new Error(result.error || ("درخواست ناموفق بود (HTTP " + response.status + ")."));
      }

      previewPlayer.src = result.url;
      previewPlayer.load();
      const costText = result.estimatedCostUsd == null
        ? "برآورد هزینه در دسترس نیست"
        : `${formatUsd(result.estimatedCostUsd)} برآورد هزینه`;
      previewCaption.textContent = `${result.name} · ${result.category} · حدود ${result.durationSeconds} ثانیه · ${result.resolution} · ${costText}`;
      previewEmpty.hidden = true;
      previewResult.hidden = false;
      setStatus("فیلم ساخته و در برنامه ذخیره شد.", "success");
      await loadGallery();
      window.dispatchEvent(new CustomEvent("media-library:refresh", {
        detail: { category: result.category, product: result.name }
      }));
      window.imageStudioWizard?.unlockAndGo(5);
    } catch (error) {
      setStatus(error instanceof Error ? error.message : "خطای ناشناخته‌ای رخ داد.", "error");
    } finally {
      button.disabled = false;
      if (buttonLabel) buttonLabel.textContent = buttonDefaultText;
      button.classList.remove("is-loading");
    }
  });

  loadGallery().catch(error => setStatus(error.message, "error"));
})();
