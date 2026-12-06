(() => {
  const list = document.querySelector("#folder-list");
  if (!list) return;

  const categoryOptions = document.querySelector("#category-folder-options");
  const productOptions = document.querySelector("#product-folder-options");
  const categoryInputIds = ["#image-category", "#video-category", "#upload-category"];
  const productInputIds = ["#image-name", "#video-name", "#upload-product"];
  const backButton = document.querySelector("#folder-back");
  const breadcrumb = document.querySelector("#folder-breadcrumb");
  const count = document.querySelector("#folder-count");
  const uploadForm = document.querySelector("#upload-form");
  const uploadFiles = document.querySelector("#upload-files");
  const uploadButton = document.querySelector("#upload-button");
  const uploadButtonDefaultText = uploadButton?.textContent || "ساخت پرامپت انگلیسی و ذخیره فایل‌ها";
  const uploadStatus = document.querySelector("#upload-status");
  const uploadPromptResult = document.querySelector("#upload-prompt-result");
  const state = { categories: [], category: null, product: null };

  const uploadKind = new URLSearchParams(window.location.search).get("mediaUpload");
  if (uploadFiles && uploadKind === "image") uploadFiles.accept = "image/jpeg,image/png,image/webp";
  if (uploadFiles && uploadKind === "video") uploadFiles.accept = "video/mp4,video/quicktime,video/webm";

  const formatBytes = bytes => {
    if (!bytes) return "";
    const units = ["بایت", "کیلوبایت", "مگابایت", "گیگابایت"];
    let value = bytes;
    let unit = 0;
    while (value >= 1024 && unit < units.length - 1) { value /= 1024; unit++; }
    return `${value.toLocaleString("fa-IR", { maximumFractionDigits: 1 })} ${units[unit]}`;
  };

  const addOptions = (datalist, values) => {
    datalist.replaceChildren();
    for (const value of values) {
      const option = document.createElement("option");
      option.value = value;
      datalist.append(option);
    }
  };

  const selectedCategory = input => state.categories.find(item => item.name === input.value);

  const syncProductOptions = categoryValue => {
    const chosenCategory = state.categories.find(item => item.name === categoryValue);
    addOptions(productOptions, chosenCategory
      ? chosenCategory.products.map(product => product.name)
      : state.categories.flatMap(category => category.products.map(product => product.name)));
  };

  categoryInputIds.forEach(selector => document.querySelector(selector)?.addEventListener("input", event => syncProductOptions(event.currentTarget.value)));

  const showRoot = () => {
    state.category = null;
    state.product = null;
    breadcrumb.textContent = "همه دسته‌ها";
    backButton.disabled = true;
    backButton.textContent = "در پوشهٔ اصلی هستی";
    const categories = state.categories;
    count.textContent = `${categories.length.toLocaleString("fa-IR")} دسته`;
    list.replaceChildren();
    if (!categories.length) {
      const empty = document.createElement("p");
      empty.className = "gallery-empty";
      empty.textContent = "هنوز پوشه‌ای ساخته نشده؛ اولین عکس یا فیلم را بارگذاری یا تولید کن.";
      list.append(empty);
      return;
    }
    for (const category of categories) {
      const button = document.createElement("button");
      button.className = "folder-entry";
      button.type = "button";
      button.innerHTML = '<span class="folder-entry-icon" aria-hidden="true">📁</span>';
      const name = document.createElement("strong");
      name.textContent = category.name;
      const detail = document.createElement("span");
      detail.textContent = `${category.products.length.toLocaleString("fa-IR")} محصول · ${category.itemCount.toLocaleString("fa-IR")} فایل`;
      button.append(name, detail);
      button.addEventListener("click", () => showCategory(category));
      list.append(button);
    }
  };

  const showCategory = category => {
    state.category = category;
    state.product = null;
    breadcrumb.textContent = category.name;
    backButton.disabled = false;
    backButton.textContent = "بازگشت";
    count.textContent = `${category.products.length.toLocaleString("fa-IR")} محصول`;
    list.replaceChildren();
    for (const product of category.products) {
      const button = document.createElement("button");
      button.className = "folder-entry";
      button.type = "button";
      button.innerHTML = '<span class="folder-entry-icon" aria-hidden="true">📁</span>';
      const name = document.createElement("strong");
      name.textContent = product.name;
      const detail = document.createElement("span");
      detail.textContent = `${product.itemCount.toLocaleString("fa-IR")} فایل`;
      button.append(name, detail);
      button.addEventListener("click", () => showProduct(product));
      list.append(button);
    }
  };

  const showProduct = product => {
    state.product = product;
    breadcrumb.textContent = `${state.category.name} / ${product.name}`;
    count.textContent = `${product.items.length.toLocaleString("fa-IR")} فایل`;
    list.replaceChildren();
    const grid = document.createElement("div");
    grid.className = "folder-media-grid";
    for (const item of product.items) {
      const card = document.createElement("article");
      card.className = "folder-media-card";
      if (item.mediaType === "image") {
        const image = document.createElement("img");
        image.src = item.url;
        image.alt = product.name;
        image.loading = "lazy";
        card.append(image);
      } else {
        const video = document.createElement("video");
        video.src = item.url;
        video.controls = true;
        video.preload = "metadata";
        card.append(video);
      }
      const meta = document.createElement("div");
      meta.className = "folder-media-meta";
      const fileName = document.createElement("strong");
      fileName.textContent = item.mediaType === "image" ? "عکس" : "فیلم";
      const size = document.createElement("span");
      size.textContent = formatBytes(item.fileSizeBytes);
      const open = document.createElement("a");
      open.href = item.url;
      open.target = "_blank";
      open.rel = "noopener noreferrer";
      open.textContent = "باز کردن فایل";
      meta.append(fileName, size, open);
      const promptDetails = document.createElement("details");
      promptDetails.className = "folder-media-prompt";
      const promptSummary = document.createElement("summary");
      promptSummary.textContent = "پرامپت انگلیسی ذخیره‌شده";
      const promptText = document.createElement("pre");
      promptText.textContent = item.prompt || "برای این رسانه پرامپتی ثبت نشده است.";
      promptDetails.append(promptSummary, promptText);
      card.append(meta, promptDetails);
      grid.append(card);
    }
    list.append(grid);
  };

  const refresh = async () => {
    const response = await fetch("/api/library", { headers: { Accept: "application/json" } });
    if (!response.ok) throw new Error("گرفتن فهرست پوشه‌ها ناموفق بود.");
    state.categories = await response.json();
    addOptions(categoryOptions, state.categories.map(category => category.name));
    syncProductOptions();
    if (state.product) {
      const category = state.categories.find(item => item.name === state.category?.name);
      const product = category?.products.find(item => item.name === state.product.name);
      if (category && product) { showCategory(category); showProduct(product); return; }
    }
    if (state.category) {
      const category = state.categories.find(item => item.name === state.category.name);
      if (category) { showCategory(category); return; }
    }
    showRoot();
  };

  backButton.addEventListener("click", () => state.product ? showCategory(state.category) : showRoot());
  window.addEventListener("media-library:refresh", async event => {
    await refresh();
    const category = state.categories.find(item => item.name === event.detail?.category);
    const product = category?.products.find(item => item.name === event.detail?.product);
    if (category && product) { showCategory(category); showProduct(product); }
  });

  uploadForm.addEventListener("submit", async event => {
    event.preventDefault();
    if (!uploadForm.reportValidity()) return;
    uploadButton.disabled = true;
    uploadButton.textContent = "در حال ساخت پرامپت و ذخیرهٔ فایل‌ها…";
    uploadStatus.textContent = "در حال ساخت پرامپت انگلیسی و ذخیره فایل‌ها…";
    uploadStatus.className = "status-message";
    uploadPromptResult.replaceChildren();
    uploadPromptResult.hidden = true;
    try {
      const response = await fetch("/api/library/upload", { method: "POST", body: new FormData(uploadForm) });
      const result = await response.json();
      if (!response.ok || !result.success) throw new Error(result.error || "بارگذاری ناموفق بود.");
      uploadStatus.textContent = `${result.uploaded.toLocaleString("fa-IR")} فایل همراه پرامپت انگلیسی در دیتابیس ذخیره شد.`;
      uploadStatus.className = "status-message is-success";
      for (const [label, prompt] of [["پرامپت انگلیسی تصویر", result.imagePrompt], ["پرامپت انگلیسی ویدیو", result.videoPrompt]]) {
        if (!prompt) continue;
        const section = document.createElement("section");
        section.className = "upload-prompt-entry";
        const heading = document.createElement("h4");
        heading.textContent = label;
        const text = document.createElement("pre");
        text.textContent = prompt;
        section.append(heading, text);
        uploadPromptResult.append(section);
      }
      uploadPromptResult.hidden = false;
      document.querySelector("#upload-files").value = "";
      await refresh();
      const category = state.categories.find(item => item.name === document.querySelector("#upload-category").value.trim());
      const product = category?.products.find(item => item.name === document.querySelector("#upload-product").value.trim());
      if (category && product) { showCategory(category); showProduct(product); }
      window.dispatchEvent(new Event("media-library:updated"));
    } catch (error) {
      uploadStatus.textContent = error instanceof Error ? error.message : "بارگذاری ناموفق بود.";
      uploadStatus.className = "status-message is-error";
    } finally {
      uploadButton.disabled = false;
      uploadButton.textContent = uploadButtonDefaultText;
    }
  });

  refresh().catch(error => {
    list.replaceChildren();
    const message = document.createElement("p");
    message.className = "gallery-empty";
    message.textContent = error.message;
    list.append(message);
  });
})();
