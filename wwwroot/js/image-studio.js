(() => {
  const form = document.querySelector("#prompt-plan-form");
  const useExistingMedia = document.querySelector("#use-existing-image-media");
  const promptInput = document.querySelector("#prompt");
  const inspirationImageInput = document.querySelector("#inspiration-image");
  const inspirationImageNote = document.querySelector("#inspiration-image-note");
  const inspirationImagePreview = document.querySelector("#inspiration-image-preview");
  const inspirationImagePreviewImg = document.querySelector("#inspiration-image-preview-img");
  const inspirationImageFileName = document.querySelector("#inspiration-image-file-name");
  const clearInspirationImage = document.querySelector("#clear-inspiration-image");
  const fullStyleEnabled = document.querySelector("#full-style-enabled");
  const mannequinSelect = document.querySelector("#mannequin-select");
  const referenceProductSelect = document.querySelector("#reference-product-select");
  const referenceProductNote = document.querySelector("#reference-product-note");
  const imageName = document.querySelector("#image-name");
  const imageCategory = document.querySelector("#image-category");
  const promptCount = document.querySelector("#prompt-count");
  const confirmPromptAi = document.querySelector("#confirm-prompt-ai");
  const planButton = document.querySelector("#plan-button");
  const planStatus = document.querySelector("#plan-status-message");
  const review = document.querySelector("#prompt-review");
  const sharedScene = document.querySelector("#shared-scene");
  const promptCards = document.querySelector("#prompt-cards");
  const confirmPrompts = document.querySelector("#confirm-prompts");
  const resolution = document.querySelector("#resolution");
  const generationCostNote = document.querySelector("#generation-cost-note");
  const generationStatus = document.querySelector("#status-message");
  const existingImageMediaNote = document.querySelector("#existing-image-media-note");
  const previewEmpty = document.querySelector("#preview-empty");
  const previewResult = document.querySelector("#preview-result");
  const previewGrid = document.querySelector("#preview-image-grid");
  const previewCaption = document.querySelector("#preview-caption");
  const imageSelectionControls = document.querySelector("#generated-image-selection-controls");
  const imageSelectionCount = document.querySelector("#generated-image-selection-count");
  const sendSelectedImagesButton = document.querySelector("#send-selected-images-to-preview");
  const sendSelectedImagesDefaultLabel = "پیش‌نمایش عکس‌های انتخاب‌شده در Instagram";
  const generatedImageFolderForm = document.querySelector("#generated-image-folder-form");
  const generatedImageCategory = document.querySelector("#generated-image-category");
  const generatedImageName = document.querySelector("#generated-image-name");
  const generatedImageFolderButton = document.querySelector("#save-generated-image-folder");
  const generatedImageFolderStatus = document.querySelector("#generated-image-folder-status");
  const gallery = document.querySelector("#gallery");
  const galleryCount = document.querySelector("#gallery-count");
  const recentBack = document.querySelector("#recent-gallery-back");
  const recentBreadcrumb = document.querySelector("#recent-gallery-breadcrumb");
  const recentFolders = { categories: [], category: null, product: null };
  let hasPlan = false;
  let planning = false;
  let generating = false;
  let imageBatchStarted = false;
  let savingGeneratedImageFolder = false;
  let generatedImageFolderSaved = false;
  let generatedImageIds = [];
  let generatedImages = [];
  let pruningGeneratedImages = false;
  const selectedGeneratedImageIds = new Set();
  window.imageStudioSelectedInstagramImages = [];
  let promptReferences = [];
  let plannedIndividualProducts = [];
  let expectedImageCount = 0;
  let inspirationImageObjectUrl = null;
  const maximumInspirationImageBytes = 4 * 1024 * 1024;
  const maximumAllReferenceImagesBytes = 8 * 1024 * 1024;
  const allowedInspirationImageTypes = new Set(["image/jpeg", "image/png", "image/webp"]);

  const updateReferenceNote = () => {
    const reference = referenceProductSelect.value === "" ? null : promptReferences[Number(referenceProductSelect.value)];
    referenceProductNote.classList.remove("is-error");
    referenceProductNote.textContent = reference
      ? `${reference.category} / ${reference.product}: ${reference.prompts.length} پرامپت قبلی همراه توضیحت به مدل فرستاده می‌شود تا سبک بصری و دکور هماهنگ شود.`
      : "اگر محصولی انتخاب کنی، پرامپت‌های تصویرهای قبلی آن همراه توضیح محصول تازه برای مدل فرستاده می‌شوند تا دکور، رنگ‌بندی و سبک عکاسی هماهنگ بماند.";
  };

  const loadPromptReferences = async () => {
    try {
      const response = await fetch("/api/images/prompt-references", { headers: { Accept: "application/json" } });
      if (!response.ok) throw new Error("گرفتن فهرست محصولات مرجع ناموفق بود.");
      promptReferences = await response.json();
      referenceProductSelect.replaceChildren();
      const emptyOption = document.createElement("option");
      emptyOption.value = "";
      emptyOption.textContent = promptReferences.length ? "بدون محصول مرجع" : "هنوز محصولی با پرامپت ذخیره‌شده نیست";
      referenceProductSelect.append(emptyOption);

      const groups = new Map();
      for (const item of promptReferences) {
        if (!groups.has(item.category)) groups.set(item.category, []);
        groups.get(item.category).push(item);
      }
      for (const [category, products] of groups) {
        const group = document.createElement("optgroup");
        group.label = category;
        products.sort((a, b) => a.product.localeCompare(b.product, "fa"));
        for (const product of products) {
          const option = document.createElement("option");
          option.value = String(promptReferences.indexOf(product));
          option.textContent = `${product.product} · ${product.promptCount} پرامپت`;
          group.append(option);
        }
        referenceProductSelect.append(group);
      }
      updateReferenceNote();
    } catch (error) {
      referenceProductNote.textContent = error instanceof Error ? error.message : "فهرست محصولات مرجع در دسترس نیست.";
      referenceProductNote.classList.add("is-error");
    }
  };

  referenceProductSelect.addEventListener("change", updateReferenceNote);

  const clearInspirationImagePreview = () => {
    if (inspirationImageObjectUrl) URL.revokeObjectURL(inspirationImageObjectUrl);
    inspirationImageObjectUrl = null;
    inspirationImagePreviewImg.removeAttribute("src");
    inspirationImageFileName.textContent = "";
    inspirationImagePreview.hidden = true;
  };

  const readFileAsDataUrl = file => new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.addEventListener("load", () => typeof reader.result === "string"
      ? resolve(reader.result)
      : reject(new Error("خواندن عکس الهام ناموفق بود.")), { once: true });
    reader.addEventListener("error", () => reject(new Error("خواندن عکس الهام ناموفق بود.")), { once: true });
    reader.readAsDataURL(file);
  });

  const serializeSceneReference = async (reference, label) => {
    if (!reference) return null;
    const payload = { description: reference.description || "" };
    if (!reference.file) return payload;
    const dataUrl = await readFileAsDataUrl(reference.file);
    const comma = dataUrl.indexOf(",");
    if (comma < 0) throw new Error(`قالب عکس مرجع ${label} برای ارسال معتبر نیست.`);
    payload.base64 = dataUrl.slice(comma + 1);
    payload.contentType = reference.file.type;
    return payload;
  };

  inspirationImageInput.addEventListener("change", () => {
    clearInspirationImagePreview();
    inspirationImageNote.classList.remove("is-error");
    const file = inspirationImageInput.files?.[0];
    if (!file) {
      inspirationImageNote.textContent = "عکس همراه توضیحت به مدل پرامپت‌نویس فرستاده می‌شود تا از فرم، جنس و جزئیات قابل‌مشاهده الهام بگیرد؛ حداکثر ۴ مگابایت. مدل پرامپت‌نویس باید قابلیت Vision داشته باشد.";
      window.dispatchEvent(new Event("inspiration-image:changed"));
      return;
    }
    if (!allowedInspirationImageTypes.has(file.type) || file.size <= 0 || file.size > maximumInspirationImageBytes) {
      inspirationImageInput.value = "";
      inspirationImageNote.textContent = "فقط عکس JPG، PNG یا WebP با اندازهٔ حداکثر ۴ مگابایت قابل‌استفاده است.";
      inspirationImageNote.classList.add("is-error");
      window.dispatchEvent(new Event("inspiration-image:changed"));
      return;
    }
    inspirationImageObjectUrl = URL.createObjectURL(file);
    inspirationImagePreviewImg.src = inspirationImageObjectUrl;
    inspirationImageFileName.textContent = `${file.name} · ${(file.size / (1024 * 1024)).toLocaleString("fa-IR", { maximumFractionDigits: 2 })} مگابایت`;
    inspirationImagePreview.hidden = false;
    inspirationImageNote.textContent = "عکس انتخاب‌شده همراه توضیحت به مدل Vision فرستاده می‌شود و برای طراحی محصول اصلی در نماهای ترکیبی و عکس‌های مستقل استفاده می‌شود.";
    window.dispatchEvent(new Event("inspiration-image:changed"));
  });

  clearInspirationImage.addEventListener("click", () => {
    inspirationImageInput.value = "";
    clearInspirationImagePreview();
    inspirationImageNote.classList.remove("is-error");
    inspirationImageNote.textContent = "عکس همراه توضیحت به مدل پرامپت‌نویس فرستاده می‌شود تا از فرم، جنس و جزئیات قابل‌مشاهده الهام بگیرد؛ حداکثر ۴ مگابایت. مدل پرامپت‌نویس باید قابلیت Vision داشته باشد.";
    window.dispatchEvent(new Event("inspiration-image:changed"));
  });

  const formatDate = value => new Intl.DateTimeFormat("fa-IR", {
    dateStyle: "medium",
    timeStyle: "short"
  }).format(new Date(value));

  const setStatus = (node, message, type) => {
    node.textContent = message;
    node.className = "status-message" + (type ? " is-" + type : "");
  };

  const updateGenerationCostNote = () => {
    if (!generationCostNote) return;
    generationCostNote.textContent = useExistingMedia.checked
      ? "با انتخاب رسانه‌های ذخیره‌شده، به مدل تصویر درخواستی فرستاده نمی‌شود."
      : expectedImageCount > 0
        ? `با رفتن به گام بعد، ساخت ${expectedImageCount.toLocaleString("fa-IR")} تصویر آغاز می‌شود؛ هر تصویر درخواست جدا به API می‌فرستد و ممکن است هزینه داشته باشد.`
        : "با تأیید پرامپت‌ها و رفتن به گام بعد، ساخت تصویرها آغاز می‌شود و ممکن است هزینه داشته باشد.";
  };

  const formatBytes = bytes => {
    if (!bytes) return "";
    const units = ["بایت", "کیلوبایت", "مگابایت", "گیگابایت"];
    let value = bytes;
    let unit = 0;
    while (value >= 1024 && unit < units.length - 1) { value /= 1024; unit++; }
    return `${value.toLocaleString("fa-IR", { maximumFractionDigits: 1 })} ${units[unit]}`;
  };

  const showRecentRoot = () => {
    recentFolders.category = null;
    recentFolders.product = null;
    recentBack.disabled = true;
    recentBack.textContent = "در پوشهٔ اصلی هستی";
    recentBreadcrumb.textContent = "همه دسته‌ها";
    galleryCount.textContent = `${recentFolders.categories.length.toLocaleString("fa-IR")} دسته`;
    gallery.replaceChildren();
    if (!recentFolders.categories.length) {
      const empty = document.createElement("p");
      empty.className = "gallery-empty";
      empty.textContent = "هنوز تصویری نساخته‌ای.";
      gallery.append(empty);
      return;
    }

    for (const category of recentFolders.categories) {
      const entry = document.createElement("button");
      entry.type = "button";
      entry.className = "folder-entry recent-folder-entry";
      const icon = document.createElement("span");
      icon.className = "folder-entry-icon";
      icon.setAttribute("aria-hidden", "true");
      icon.textContent = "📁";
      const name = document.createElement("strong");
      name.textContent = category.name;
      const details = document.createElement("span");
      details.textContent = `${category.products.length.toLocaleString("fa-IR")} محصول · ${category.itemCount.toLocaleString("fa-IR")} فایل`;
      entry.append(icon, name, details);
      entry.addEventListener("click", () => showRecentCategory(category));
      gallery.append(entry);
    }
  };

  const showRecentCategory = category => {
    recentFolders.category = category;
    recentFolders.product = null;
    recentBack.disabled = false;
    recentBack.textContent = "بازگشت";
    recentBreadcrumb.textContent = category.name;
    galleryCount.textContent = `${category.products.length.toLocaleString("fa-IR")} محصول`;
    gallery.replaceChildren();
    for (const product of category.products) {
      const entry = document.createElement("button");
      entry.type = "button";
      entry.className = "folder-entry recent-folder-entry";
      const icon = document.createElement("span");
      icon.className = "folder-entry-icon";
      icon.setAttribute("aria-hidden", "true");
      icon.textContent = "📂";
      const name = document.createElement("strong");
      name.textContent = product.name;
      const details = document.createElement("span");
      details.textContent = `${product.itemCount.toLocaleString("fa-IR")} فایل`;
      entry.append(icon, name, details);
      entry.addEventListener("click", () => showRecentProduct(product));
      gallery.append(entry);
    }
  };

  const showRecentProduct = product => {
    recentFolders.product = product;
    recentBack.disabled = false;
    recentBack.textContent = "بازگشت";
    recentBreadcrumb.textContent = `${recentFolders.category.name} / ${product.name}`;
    galleryCount.textContent = `${product.items.length.toLocaleString("fa-IR")} فایل`;
    gallery.replaceChildren();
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
      fileName.textContent = item.fileName || (item.mediaType === "image" ? "عکس" : "فیلم");
      const info = document.createElement("span");
      info.textContent = `${item.mediaType === "image" ? "تصویر" : "فیلم"} · ${formatBytes(item.fileSizeBytes)} · ${formatDate(item.createdAtUtc)}`;
      const open = document.createElement("a");
      open.href = item.url;
      open.target = "_blank";
      open.rel = "noopener noreferrer";
      open.textContent = "باز کردن فایل";
      meta.append(fileName, info, open);
      card.append(meta);
      grid.append(card);
    }
    gallery.append(grid);
  };

  const loadGallery = async () => {
    const response = await fetch("/api/library", { headers: { Accept: "application/json" } });
    if (!response.ok) throw new Error("گرفتن فهرست پوشه‌ها ناموفق بود.");
    recentFolders.categories = await response.json();
    const category = recentFolders.categories.find(item => item.name === recentFolders.category?.name);
    const product = category?.products.find(item => item.name === recentFolders.product?.name);
    if (category && product) { showRecentCategory(category); showRecentProduct(product); }
    else if (category) showRecentCategory(category);
    else showRecentRoot();
  };

  recentBack.addEventListener("click", () => recentFolders.product
    ? showRecentCategory(recentFolders.category)
    : showRecentRoot());

  window.addEventListener("media-library:refresh", () => loadGallery().catch(error => setStatus(planStatus, error.message, "error")));
  window.addEventListener("media-library:updated", () => loadGallery().catch(error => setStatus(planStatus, error.message, "error")));

  const renderPlan = plan => {
    promptCards.replaceChildren();
    sharedScene.textContent = "دکور ثابت مجموعه: " + plan.sharedScene;
    plannedIndividualProducts = Array.isArray(plan.individualProducts) ? plan.individualProducts : [];
    expectedImageCount = Array.isArray(plan.shots) ? plan.shots.length : 0;
    imageBatchStarted = false;
    generatedImageIds = [];
    generatedImages = [];
    generatedImageFolderSaved = false;
    window.imageStudioSelectedInstagramImages = [];
    selectedGeneratedImageIds.clear();
    if (imageSelectionControls) imageSelectionControls.hidden = true;
    generatedImageFolderForm.hidden = true;
    previewGrid.replaceChildren();
    previewResult.hidden = true;
    previewEmpty.hidden = false;
    previewCaption.textContent = "";
    window.imageStudioWizard?.setImageFolderPending(false);

    plan.shots.forEach((shot, index) => {
      const card = document.createElement("article");
      card.className = "prompt-shot-card";
      const heading = document.createElement("div");
      heading.className = "prompt-shot-heading";
      const title = document.createElement("h3");
      title.textContent = `${index + 1}. ${shot.title}`;
      const mark = document.createElement("span");
      mark.className = "image-category";
      mark.textContent = shot.isStandalone
        ? `${shot.category} · ${shot.item}${shot.brandMark ? " · نشان sh" : " · بدون نوشته"}`
        : shot.brandMark ? "نمای ترکیبی · نشان sh" : "نمای ترکیبی";
      heading.append(title, mark);

      const details = document.createElement("p");
      details.className = "prompt-shot-details";
      details.textContent = `نورپردازی: ${shot.lighting} · تکنیک: ${shot.technique}`;

      const label = document.createElement("label");
      label.htmlFor = `image-prompt-${index}`;
      label.textContent = "پرامپت نهایی برای مدل تصویر (English):";
      const persianLabel = document.createElement("label");
      persianLabel.htmlFor = `image-prompt-fa-${index}`;
      persianLabel.textContent = "شرح فارسی (فقط نمایشی):";
      const persianSummary = document.createElement("textarea");
      persianSummary.id = `image-prompt-fa-${index}`;
      persianSummary.className = "prompt-persian-summary";
      persianSummary.readOnly = true;
      persianSummary.rows = 5;
      persianSummary.value = [
        shot.isStandalone ? `محصول مستقل: ${shot.category} / ${shot.item}` : "این نما همهٔ محصولات را در یک استایل نشان می‌دهد",
        `نما: ${shot.angle}`,
        `نورپردازی: ${shot.lighting}`,
        `تکنیک عکاسی: ${shot.technique}`,
        `دکور ثابت مجموعه: ${plan.sharedScene}`,
        `توضیح نما: ${shot.title}`
      ].join("\n");
      const textarea = document.createElement("textarea");
      textarea.id = `image-prompt-${index}`;
      textarea.className = "image-prompt-editor";
      textarea.maxLength = 2000;
      textarea.value = shot.prompt;
      textarea.addEventListener("input", () => {
        confirmPrompts.checked = false;
        confirmPrompts.dispatchEvent(new Event("change", { bubbles: true }));
      });
      card.append(heading, details, persianLabel, persianSummary, label, textarea);
      promptCards.append(card);
    });

    hasPlan = true;
    confirmPrompts.checked = false;
    confirmPrompts.dispatchEvent(new Event("change", { bubbles: true }));
    review.hidden = false;
    updateGenerationCostNote();
    window.imageStudioWizard?.unlockAndGo(2);
    review.scrollIntoView({ behavior: "smooth", block: "start" });
  };

  const renderResults = images => {
    if (!Array.isArray(images) || images.length === 0) return;
    generatedImages = images;
    generatedImageFolderSaved = false;
    selectedGeneratedImageIds.clear();
    generatedImageIds = images
      .filter(item => item.kind === "combined" || (item.kind === "individual" && item.standaloneGroupIndex === 0))
      .map(item => item.id)
      .filter(id => typeof id === "string" && id.length > 0);
    previewGrid.replaceChildren();
    images.forEach((item, index) => {
      const card = document.createElement("article");
      card.className = "generated-image-result";
      card.dataset.imageId = item.id || "";
      card.dataset.kind = item.kind || "combined";
      const link = document.createElement("a");
      link.className = "generated-image-link";
      link.href = item.url;
      link.target = "_blank";
      link.rel = "noopener noreferrer";
      const image = document.createElement("img");
      image.src = item.url;
      image.alt = item.name || `تصویر ${index + 1}`;
      const caption = document.createElement("span");
      caption.textContent = item.kind === "individual"
        ? `مستقل · ${item.category} / ${item.name} · ${item.imageInGroupIndex === 1 ? "نشان sh" : "بدون نوشته"}`
        : `ترکیبی · ${item.name || `تصویر ${index + 1}`}`;
      const refineOverlay = document.createElement("div");
      refineOverlay.className = "generated-image-refining-overlay";
      refineOverlay.textContent = "در حال بازسازی همین عکس…";
      refineOverlay.hidden = true;
      refineOverlay.setAttribute("aria-live", "polite");
      link.append(image, caption, refineOverlay);

      const selectionLabel = document.createElement("label");
      selectionLabel.className = "generated-image-select";
      const checkbox = document.createElement("input");
      checkbox.type = "checkbox";
      checkbox.value = item.id;
      checkbox.setAttribute("aria-label", `انتخاب ${item.name || `تصویر ${index + 1}`} برای پست اینستاگرام`);
      checkbox.addEventListener("change", () => {
        if (checkbox.checked) selectedGeneratedImageIds.add(item.id);
        else selectedGeneratedImageIds.delete(item.id);
        updateGeneratedImageSelection();
      });
      selectionLabel.append(checkbox, document.createTextNode("انتخاب برای پیش‌نمایش پست"));

      const editButton = document.createElement("button");
      editButton.type = "button";
      editButton.className = "secondary-button generated-image-edit-button";
      editButton.textContent = "ویرایش";
      editButton.dataset.readyLabel = "ویرایش";
      editButton.setAttribute("aria-label", `ویرایش پرامپت فارسی ${item.name || `تصویر ${index + 1}`}`);
      const deleteButton = document.createElement("button");
      deleteButton.type = "button";
      deleteButton.className = "secondary-button generated-image-delete-button";
      deleteButton.textContent = "حذف";
      deleteButton.dataset.readyLabel = "حذف";
      deleteButton.setAttribute("aria-label", `حذف تصویر ${item.name || index + 1}`);
      const imageActions = document.createElement("div");
      imageActions.className = "generated-image-actions";
      imageActions.append(selectionLabel, editButton, deleteButton);
      const editPanel = document.createElement("div");
      editPanel.className = "generated-image-edit-panel";
      editPanel.hidden = true;
      const editLabel = document.createElement("label");
      editLabel.textContent = "پرامپت فارسی این تصویر";
      const promptEditor = document.createElement("textarea");
      promptEditor.maxLength = 4000;
      promptEditor.minLength = 3;
      promptEditor.required = true;
      const editStatus = document.createElement("p");
      editStatus.className = "status-message";
      editStatus.setAttribute("role", "status");
      const refineButton = document.createElement("button");
      refineButton.type = "button";
      refineButton.className = "primary-button";
      refineButton.textContent = "اصلاح و بازسازی همین عکس";
      refineButton.dataset.readyLabel = "اصلاح و بازسازی همین عکس";
      editLabel.htmlFor = `refine-image-prompt-${index}`;
      promptEditor.id = editLabel.htmlFor;
      editPanel.append(editLabel, promptEditor, editStatus, refineButton);

      editButton.addEventListener("click", async () => {
        if (!editPanel.hidden && promptEditor.value) {
          editPanel.hidden = true;
          editButton.textContent = "ویرایش";
          editButton.dataset.readyLabel = "ویرایش";
          return;
        }
        editPanel.hidden = false;
        editButton.disabled = true;
        editButton.dataset.busy = "true";
        editButton.dataset.busyLabel = "در حال دریافت ترجمهٔ پرامپت…";
        editButton.textContent = editButton.dataset.busyLabel;
        setStatus(editStatus, "در حال نمایش ترجمهٔ فارسی پرامپت…", "");
        try {
          const response = await fetch(`/api/images/${encodeURIComponent(item.id)}/prompt-persian`, {
            method: "POST",
            headers: { Accept: "application/json" }
          });
          const result = await response.json();
          if (!response.ok || !result.success) throw new Error(result.error || `درخواست ناموفق بود (HTTP ${response.status}).`);
          item.persianPrompt = result.persianPrompt;
          promptEditor.value = result.persianPrompt;
          setStatus(editStatus, "پرامپت فارسی را ویرایش کن؛ با زدن دکمهٔ پایین فقط همین عکس دوباره ساخته می‌شود.", "success");
          editButton.textContent = "بستن";
          editButton.dataset.readyLabel = "بستن";
        } catch (error) {
          setStatus(editStatus, error instanceof Error ? error.message : "ترجمهٔ پرامپت ناموفق بود.", "error");
          editButton.textContent = "تلاش دوباره برای نمایش پرامپت";
          editButton.dataset.readyLabel = "تلاش دوباره برای نمایش پرامپت";
        } finally {
          editButton.dataset.busy = "false";
          editButton.disabled = pruningGeneratedImages;
          editButton.textContent = pruningGeneratedImages ? "در حال حذف عکس‌های بدون تیک…" : editButton.dataset.readyLabel;
        }
      });

      deleteButton.addEventListener("click", async () => {
        if (deleteButton.disabled || !window.confirm("این عکس از کتابخانه حذف شود؟ این کار قابل بازگشت نیست.")) return;
        const editReadyLabel = editButton.dataset.readyLabel;
        deleteButton.dataset.busy = "true";
        deleteButton.dataset.busyLabel = "در حال حذف عکس…";
        editButton.dataset.busy = "true";
        editButton.dataset.busyLabel = "در حال حذف عکس…";
        refineButton.dataset.busy = "true";
        refineButton.dataset.busyLabel = "در حال حذف عکس…";
        deleteButton.disabled = true;
        editButton.disabled = true;
        refineButton.disabled = true;
        deleteButton.textContent = deleteButton.dataset.busyLabel;
        editButton.textContent = editButton.dataset.busyLabel;
        refineButton.textContent = refineButton.dataset.busyLabel;
        try {
          const response = await fetch(`/api/images/${encodeURIComponent(item.id)}`, {
            method: "DELETE",
            headers: { Accept: "application/json" }
          });
          const result = await response.json();
          if (!response.ok || !result.success) throw new Error(result.error || `حذف عکس ناموفق بود (HTTP ${response.status}).`);
          card.remove();
          generatedImages = generatedImages.filter(imageItem => imageItem.id !== item.id);
          generatedImageIds = generatedImageIds.filter(imageId => imageId !== item.id);
          selectedGeneratedImageIds.delete(item.id);
          window.imageStudioSelectedInstagramImages = window.imageStudioSelectedInstagramImages.filter(imageItem => imageItem.id !== item.id);
          if (!generatedImages.length) {
            imageSelectionControls.hidden = true;
            previewResult.hidden = true;
            previewEmpty.hidden = false;
          }
          generatedImageFolderForm.hidden = generatedImageIds.length === 0;
          if (!generatedImageIds.length) window.imageStudioWizard?.setImageFolderPending(false);
          updateGeneratedImageSelection();
          setStatus(generationStatus, "عکس از کتابخانه حذف شد.", "success");
          window.dispatchEvent(new CustomEvent("media-library:updated"));
        } catch (error) {
          setStatus(generationStatus, error instanceof Error ? error.message : "حذف عکس ناموفق بود.", "error");
          deleteButton.dataset.busy = "false";
          editButton.dataset.busy = "false";
          deleteButton.disabled = pruningGeneratedImages;
          deleteButton.textContent = pruningGeneratedImages ? "در حال حذف عکس‌های بدون تیک…" : deleteButton.dataset.readyLabel;
          editButton.dataset.readyLabel = editReadyLabel;
          editButton.disabled = pruningGeneratedImages;
          editButton.textContent = pruningGeneratedImages ? "در حال حذف عکس‌های بدون تیک…" : editReadyLabel;
          refineButton.dataset.busy = "false";
          refineButton.disabled = pruningGeneratedImages;
          refineButton.textContent = pruningGeneratedImages ? "در حال حذف عکس‌های بدون تیک…" : refineButton.dataset.readyLabel;
        }
      });

      refineButton.addEventListener("click", async () => {
        if (refineButton.disabled || !promptEditor.reportValidity()) return;
        const editReadyLabel = editButton.dataset.readyLabel;
        editButton.dataset.busy = "true";
        editButton.dataset.busyLabel = "در حال اصلاح همین عکس…";
        deleteButton.dataset.busy = "true";
        deleteButton.dataset.busyLabel = "در حال اصلاح عکس…";
        refineButton.dataset.busy = "true";
        refineButton.dataset.busyLabel = "در حال اصلاح عکس…";
        refineButton.disabled = true;
        editButton.disabled = true;
        deleteButton.disabled = true;
        refineButton.textContent = refineButton.dataset.busyLabel;
        editButton.textContent = editButton.dataset.busyLabel;
        deleteButton.textContent = deleteButton.dataset.busyLabel;
        refineOverlay.hidden = false;
        setStatus(editStatus, "در حال ارسال همین عکس به مدل برای اصلاح…", "");
        try {
          const response = await fetch(`/api/images/${encodeURIComponent(item.id)}/refine`, {
            method: "POST",
            headers: { "Content-Type": "application/json", Accept: "application/json" },
            body: JSON.stringify({ persianPrompt: promptEditor.value.trim(), confirmPaidGeneration: true })
          });
          const result = await response.json();
          if (!response.ok || !result.success) throw new Error(result.error || `اصلاح ناموفق بود (HTTP ${response.status}).`);
          Object.assign(item, result);
          const refreshedUrl = new URL(result.url, window.location.href);
          refreshedUrl.searchParams.set("v", String(Date.now()));
          link.href = refreshedUrl.href;
          image.addEventListener("load", () => { refineOverlay.hidden = true; }, { once: true });
          image.addEventListener("error", () => { refineOverlay.hidden = true; }, { once: true });
          image.src = refreshedUrl.href;
          image.alt = `${result.category} / ${result.name}`;
          promptEditor.value = result.persianPrompt;
          setStatus(editStatus, "همین عکس اصلاح و در کتابخانه جایگزین شد.", "success");
          window.dispatchEvent(new CustomEvent("generated-image:refined", { detail: { image: item } }));
          window.dispatchEvent(new CustomEvent("media-library:updated", { detail: { category: result.category, product: result.name } }));
        } catch (error) {
          refineOverlay.hidden = true;
          setStatus(editStatus, error instanceof Error ? error.message : "اصلاح تصویر ناموفق بود.", "error");
        } finally {
          refineButton.dataset.busy = "false";
          refineButton.disabled = pruningGeneratedImages;
          refineButton.textContent = pruningGeneratedImages ? "در حال حذف عکس‌های بدون تیک…" : refineButton.dataset.readyLabel;
          editButton.dataset.busy = "false";
          editButton.dataset.readyLabel = editReadyLabel;
          editButton.disabled = pruningGeneratedImages;
          editButton.textContent = pruningGeneratedImages ? "در حال حذف عکس‌های بدون تیک…" : editReadyLabel;
          deleteButton.dataset.busy = "false";
          deleteButton.disabled = pruningGeneratedImages;
          deleteButton.textContent = pruningGeneratedImages ? "در حال حذف عکس‌های بدون تیک…" : deleteButton.dataset.readyLabel;
        }
      });

      card.append(link, imageActions, editPanel);
      previewGrid.append(card);
    });
    if (imageSelectionControls) imageSelectionControls.hidden = false;
    updateGeneratedImageSelection();
    previewCaption.textContent = `تصویرهای ذخیره‌شده: ${images.length} از ${expectedImageCount || images.length} · چهار تصویر ترکیبی و جفت‌های مستقل`;
    previewEmpty.hidden = true;
    previewResult.hidden = false;
    generatedImageCategory.value = imageCategory.value.trim() || images.find(item => item.kind === "combined")?.category || images[0]?.category || "";
    generatedImageName.value = imageName.value.trim() || images.find(item => item.kind === "combined")?.name || "";
    generatedImageFolderForm.hidden = generatedImageIds.length === 0;
    generatedImageFolderButton.disabled = false;
    window.imageStudioWizard?.setImageFolderPending(generatedImageIds.length > 0, "ابتدا دسته و نام محصول را ذخیره کن");
    setStatus(generatedImageFolderStatus, "", "");
    window.dispatchEvent(new CustomEvent("media-library:updated"));
  };

  const updateGeneratedImageSelection = () => {
    const selectedCount = selectedGeneratedImageIds.size;
    if (imageSelectionCount) imageSelectionCount.textContent = `${selectedCount.toLocaleString("fa-IR")} عکس انتخاب شده · حداکثر ۲۰ عکس`;
    const folderNeedsSaving = generatedImageIds.length > 0 && !generatedImageFolderSaved;
    if (sendSelectedImagesButton) {
      const reason = pruningGeneratedImages
        ? "در حال حذف عکس‌های بدون تیک…"
        : folderNeedsSaving
          ? "ابتدا دسته و نام محصول را ذخیره کن"
          : selectedCount < 1
            ? "ابتدا یک عکس را تیک بزن"
            : selectedCount > 20
              ? "حداکثر ۲۰ عکس را انتخاب کن"
              : "";
      sendSelectedImagesButton.disabled = Boolean(reason);
      sendSelectedImagesButton.textContent = reason || sendSelectedImagesDefaultLabel;
    }
    previewGrid.querySelectorAll(".generated-image-select input").forEach(checkbox => {
      checkbox.disabled = pruningGeneratedImages || (!checkbox.checked && selectedCount >= 20);
    });
    previewGrid.querySelectorAll(".generated-image-actions button").forEach(button => {
      if (!button.dataset.readyLabel) button.dataset.readyLabel = button.textContent;
      const busy = button.dataset.busy === "true";
      button.disabled = pruningGeneratedImages || busy;
      button.textContent = pruningGeneratedImages
        ? "در حال حذف عکس‌های بدون تیک…"
        : busy ? button.dataset.busyLabel || "در حال انجام کار…" : button.dataset.readyLabel;
    });
    previewGrid.querySelectorAll(".generated-image-edit-panel button").forEach(button => {
      if (!button.dataset.readyLabel) button.dataset.readyLabel = button.textContent;
      const busy = button.dataset.busy === "true";
      button.disabled = pruningGeneratedImages || busy;
      button.textContent = pruningGeneratedImages
        ? "در حال حذف عکس‌های بدون تیک…"
        : busy ? button.dataset.busyLabel || "در حال انجام کار…" : button.dataset.readyLabel;
    });
  };

  const retainCheckedGeneratedImages = async () => {
    if (!generatedImages.length) return [];
    if (pruningGeneratedImages) throw new Error("در حال پاک‌سازی عکس‌های بدون تیک هستیم؛ کمی صبر کن.");
    const batchImages = [...generatedImages];
    const selectedImages = batchImages.filter(item => selectedGeneratedImageIds.has(item.id));
    if (selectedImages.length > 20) throw new Error("برای پست Instagram حداکثر ۲۰ عکس را تیک بزن.");
    pruningGeneratedImages = true;
    updateGeneratedImageSelection();
    setStatus(generationStatus, "در حال نگه‌داشتن عکس‌های تیک‌خورده و حذف بقیه از کتابخانه…", "");
    try {
      const response = await fetch("/api/images/retain-batch", {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify({
          imageIds: batchImages.map(item => item.id),
          keepImageIds: selectedImages.map(item => item.id),
          confirmDeleteUnchecked: true
        })
      });
      const result = await response.json();
      if (!response.ok || !result.success) throw new Error(result.error || `پاک‌سازی عکس‌های بدون تیک ناموفق بود (HTTP ${response.status}).`);

      const selectedIds = new Set(selectedImages.map(item => item.id));
      const removedIds = new Set(batchImages.filter(item => !selectedIds.has(item.id)).map(item => item.id));
      generatedImages = selectedImages;
      generatedImageIds = generatedImageIds.filter(id => selectedIds.has(id));
      selectedGeneratedImageIds.clear();
      selectedImages.forEach(item => selectedGeneratedImageIds.add(item.id));
      previewGrid.querySelectorAll(".generated-image-result").forEach(card => {
        if (removedIds.has(card.dataset.imageId)) card.remove();
      });
      window.imageStudioSelectedInstagramImages = [...selectedImages];
      imageSelectionControls.hidden = selectedImages.length === 0;
      previewResult.hidden = selectedImages.length === 0;
      previewEmpty.hidden = selectedImages.length > 0;
      generatedImageFolderForm.hidden = generatedImageIds.length === 0;
      if (!generatedImageIds.length) window.imageStudioWizard?.setImageFolderPending(false);
      updateGeneratedImageSelection();
      if (result.deletedCount > 0) {
        setStatus(generationStatus,
          `${Number(result.deletedCount).toLocaleString("fa-IR")} عکس بدون تیک از کتابخانه حذف شد؛ ${Number(result.keptCount).toLocaleString("fa-IR")} عکس تیک‌خورده باقی ماند.`, "success");
      }
      window.dispatchEvent(new CustomEvent("media-library:updated"));
      return selectedImages;
    } finally {
      pruningGeneratedImages = false;
      updateGeneratedImageSelection();
    }
  };

  const goToInstagramPreviewWithCheckedImages = () => {
    if (!generatedImageFolderForm.hidden && !generatedImageFolderSaved) {
      setStatus(generatedImageFolderStatus, "ابتدا دسته و نام محصول را در فرم ذخیره کن؛ سپس عکس‌های بدون تیک حذف می‌شوند.", "error");
      generatedImageFolderForm.scrollIntoView({ behavior: "smooth", block: "center" });
      return;
    }
    window.imageStudioWizard?.unlockAndGo(5);
  };

  sendSelectedImagesButton?.addEventListener("click", goToInstagramPreviewWithCheckedImages);

  window.addEventListener("generated-images:before-advance", event => {
    if (!generatedImages.length) return;
    event.preventDefault();
    event.detail?.setBusy?.(true);
    retainCheckedGeneratedImages()
      .then(() => event.detail?.proceed?.())
      .catch(error => setStatus(generationStatus,
        error instanceof Error ? error.message : "حذف عکس‌های بدون تیک ناموفق بود؛ به گام بعد نرفتیم.", "error"))
      .finally(() => event.detail?.setBusy?.(false));
  });

  generatedImageFolderForm.addEventListener("submit", async event => {
    event.preventDefault();
    if (savingGeneratedImageFolder || generatedImageIds.length === 0 || !generatedImageFolderForm.reportValidity()) return;

    savingGeneratedImageFolder = true;
    generatedImageFolderButton.disabled = true;
    generatedImageFolderButton.textContent = "در حال ذخیرهٔ دسته و نام محصول…";
    generatedImageFolderButton.classList.add("is-loading");
    window.imageStudioWizard?.setImageFolderPending(true, "در حال ذخیرهٔ دسته و نام محصول…");
    setStatus(generatedImageFolderStatus, "در حال ذخیرهٔ دسته و نام برای تصویرها…", "");
    try {
      const response = await fetch("/api/images/organize-batch", {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify({
          imageIds: generatedImageIds,
          category: generatedImageCategory.value.trim(),
          name: generatedImageName.value.trim()
        })
      });
      const result = await response.json();
      if (!response.ok || !result.success) {
        throw new Error(result.error || `ذخیره ناموفق بود (HTTP ${response.status}).`);
      }

      imageCategory.value = result.category;
      imageName.value = result.name;
      generatedImageFolderSaved = true;
      updateGeneratedImageSelection();
      const organizedIds = new Set(result.imageIds || []);
      generatedImages.forEach(item => {
        if (organizedIds.has(item.id)) {
          item.category = result.category;
          item.name = result.name;
        }
      });
      previewGrid.querySelectorAll(".generated-image-result").forEach((card, index) => {
        if (!organizedIds.has(card.dataset.imageId)) return;
        const image = card.querySelector("img");
        const caption = card.querySelector("span");
        const mainProductIndex = Array.from(previewGrid.querySelectorAll(".generated-image-result"))
          .filter(item => organizedIds.has(item.dataset.imageId)).indexOf(card) + 1;
        if (image) image.alt = `${result.name}، تصویر ${mainProductIndex}`;
        if (caption) caption.textContent = `${card.dataset.kind === "combined" ? "ترکیبی" : "مستقل"} · ${result.name} · ${mainProductIndex}`;
      });
      previewCaption.textContent = `تصویرهای ترکیبی و محصول اصلی در ${result.category} / ${result.name} ذخیره شدند؛ عکس‌های فول‌استایل هرکدام در پوشهٔ خودشان هستند.`;
      setStatus(generatedImageFolderStatus, `${Number(result.count).toLocaleString("fa-IR")} تصویر ترکیبی و محصول اصلی در «${result.category} / ${result.name}» ذخیره شدند. عکس‌های مستقل انتخاب‌های فول‌استایل در دسته و نام اختصاصی خود ذخیره شده‌اند.`, "success");
      window.dispatchEvent(new CustomEvent("media-library:updated", {
        detail: { category: result.category, product: result.name }
      }));
      window.imageStudioWizard?.setImageFolderPending(false);
      window.imageStudioWizard?.unlock(4);
    } catch (error) {
      setStatus(generatedImageFolderStatus, error instanceof Error ? error.message : "ذخیرهٔ پوشه ناموفق بود.", "error");
    } finally {
      savingGeneratedImageFolder = false;
      generatedImageFolderButton.disabled = false;
      generatedImageFolderButton.textContent = "ذخیره در کتابخانه";
      generatedImageFolderButton.classList.remove("is-loading");
      if (!generatedImageFolderSaved) window.imageStudioWizard?.setImageFolderPending(true, "دسته و نام محصول ذخیره نشده؛ ابتدا ذخیره کن");
    }
  });

  promptInput.addEventListener("input", () => {
    promptCount.textContent = promptInput.value.length.toLocaleString("fa-IR") + " / ۲۰۰۰";
    invalidatePlan();
  });

  const invalidatePlan = () => {
    hasPlan = false;
    imageBatchStarted = false;
    confirmPrompts.checked = false;
    confirmPrompts.dispatchEvent(new Event("change", { bubbles: true }));
    review.hidden = true;
    updateGenerationCostNote();
  };
  window.addEventListener("full-style:changed", invalidatePlan);
  window.addEventListener("inspiration-image:changed", invalidatePlan);
  window.addEventListener("mannequin:selection-changed", invalidatePlan);
  referenceProductSelect.addEventListener("change", invalidatePlan);

  confirmPrompts.addEventListener("change", updateGenerationCostNote);
  const imageResolutionField = resolution.closest(".metadata-field");
  useExistingMedia?.addEventListener("change", () => {
    const usingSavedImages = useExistingMedia.checked;
    if (imageResolutionField) imageResolutionField.hidden = usingSavedImages;
    resolution.disabled = usingSavedImages;
    if (existingImageMediaNote) existingImageMediaNote.hidden = !usingSavedImages;
    if (!generatedImageIds.length && !generating) imageBatchStarted = false;
    updateGenerationCostNote();
  });

  form.addEventListener("submit", async event => {
    event.preventDefault();
    if (!form.reportValidity() || planning) return;

    planning = true;
    planButton.disabled = true;
    const planButtonLabel = planButton.querySelector(".button-label");
    const readyPlanButtonText = planButtonLabel?.textContent || "ساخت پرامپت‌ها";
    if (planButtonLabel) planButtonLabel.textContent = "در حال ساخت پرامپت‌ها…";
    planButton.classList.add("is-loading");
    setStatus(planStatus, "در حال نوشتن پرامپت‌های ترکیبی و مستقل…", "");

    try {
      const inspirationFile = inspirationImageInput.files?.[0] ?? null;
      const fullStyleReferenceFiles = window.fullStyleWizard?.getReferenceImages() || [];
      const sceneReferences = window.fullStyleWizard?.getSceneReferences() || {};
      const sceneReferenceFiles = [sceneReferences.location?.file, sceneReferences.humanModel?.file].filter(Boolean);
      const totalReferenceBytes = (inspirationFile?.size || 0)
        + fullStyleReferenceFiles.reduce((sum, item) => sum + item.file.size, 0)
        + sceneReferenceFiles.reduce((sum, file) => sum + file.size, 0);
      if (totalReferenceBytes > maximumAllReferenceImagesBytes)
        throw new Error("مجموع عکس الهام، دسته‌ها، لوکیشن و مدل انسانی نباید از ۸ مگابایت بیشتر شود.");
      let inspirationImagePayload = {};
      if (inspirationFile) {
        const dataUrl = await readFileAsDataUrl(inspirationFile);
        const comma = dataUrl.indexOf(",");
        if (comma < 0) throw new Error("قالب عکس الهام برای ارسال معتبر نیست.");
        inspirationImagePayload = {
          inspirationImageBase64: dataUrl.slice(comma + 1),
          inspirationImageContentType: inspirationFile.type
        };
      }
      const fullStyleReferenceImages = [];
      for (const reference of fullStyleReferenceFiles) {
        const dataUrl = await readFileAsDataUrl(reference.file);
        const comma = dataUrl.indexOf(",");
        if (comma < 0) throw new Error(`قالب عکس مرجع دستهٔ ${reference.category} برای ارسال معتبر نیست.`);
        fullStyleReferenceImages.push({
          category: reference.category,
          base64: dataUrl.slice(comma + 1),
          contentType: reference.file.type
        });
      }
      const locationReference = await serializeSceneReference(sceneReferences.location, "لوکیشن");
      const humanModelReference = await serializeSceneReference(sceneReferences.humanModel, "مدل انسانی");
      const response = await fetch("/api/images/plan", {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify({
          description: promptInput.value.trim(),
          referenceCategory: referenceProductSelect.value === "" ? null : promptReferences[Number(referenceProductSelect.value)]?.category,
          referenceProduct: referenceProductSelect.value === "" ? null : promptReferences[Number(referenceProductSelect.value)]?.product,
          fullStyleEnabled: fullStyleEnabled.checked,
          fullStyleSelections: window.fullStyleWizard?.getSelections() || [],
          fullStyleReferenceImages,
          locationReference,
          humanModelReference,
          mannequinId: humanModelReference ? null : mannequinSelect.value || null,
          ...inspirationImagePayload,
          confirmPaidGeneration: confirmPromptAi.checked
        })
      });
      const result = await response.json();
      if (!response.ok || !result.success) {
        throw new Error(result.error || `درخواست ناموفق بود (HTTP ${response.status}).`);
      }

      renderPlan(result);
      const reference = referenceProductSelect.value === "" ? null : promptReferences[Number(referenceProductSelect.value)];
      const successDetails = [];
      if (reference) successDetails.push(`با سبک ${reference.category} / ${reference.product} هماهنگ شدند`);
      if (inspirationFile) successDetails.push("با توضیحت و عکس الهام ترکیب شدند");
      if (fullStyleReferenceFiles.length) successDetails.push(`${fullStyleReferenceFiles.length} عکس دسته‌ای بررسی شد`);
      if (locationReference) successDetails.push("در لوکیشن مرجع چیده شدند");
      if (humanModelReference) successDetails.push("با همان مدل انسانی ساخته می‌شوند");
      const selectedItemPairCount = Math.max(0, plannedIndividualProducts.length - 1);
      setStatus(planStatus, `${result.shots.length.toLocaleString("fa-IR")} پرامپت آماده شد: چهار نمای ترکیبی، یک جفت برای محصول اصلی و ${selectedItemPairCount} جفت برای انتخاب‌های فول‌استایل${successDetails.length ? `؛ ${successDetails.join(" و ")}` : ""}. همه را بررسی و تأیید کن.`, "success");
    } catch (error) {
      setStatus(planStatus, error instanceof Error ? error.message : "ساخت پرامپت ناموفق بود.", "error");
    } finally {
      planning = false;
      planButton.disabled = false;
      if (planButtonLabel) planButtonLabel.textContent = readyPlanButtonText;
      planButton.classList.remove("is-loading");
    }
  });

  const markGeneratedFolderUnsaved = () => {
    if (!generatedImageIds.length || generatedImageFolderForm.hidden) return;
    generatedImageFolderSaved = false;
    window.imageStudioWizard?.setImageFolderPending(true, "دسته یا نام محصول تغییر کرده؛ ابتدا ذخیره کن");
    updateGeneratedImageSelection();
  };
  generatedImageCategory.addEventListener("input", markGeneratedFolderUnsaved);
  generatedImageName.addEventListener("input", markGeneratedFolderUnsaved);

  const startImageGeneration = async () => {
    if (imageBatchStarted || generating || !hasPlan || !confirmPrompts.checked) return;
    if (useExistingMedia.checked) {
      imageBatchStarted = true;
      setStatus(generationStatus, "از تصاویر ذخیره‌شده استفاده می‌شود؛ هیچ درخواستی به مدل تصویر ارسال نشد.", "success");
      window.imageStudioWizard?.setImageFolderPending(false);
      return;
    }

    const promptFields = Array.from(promptCards.querySelectorAll(".image-prompt-editor"));
    const prompts = promptFields.map(field => field.value.trim());
    const requiredPromptCount = 4 + plannedIndividualProducts.length * 2;
    if (plannedIndividualProducts.length < 1 || prompts.length !== requiredPromptCount) {
      setStatus(generationStatus, `برای ساخت باید چهار پرامپت ترکیبی و برای محصول اصلی و هر انتخاب فول‌استایل دو پرامپت مستقل (مجموعاً ${requiredPromptCount}) ارسال شود؛ اکنون ${prompts.length} کادر پیدا شد.`, "error");
      return;
    }
    const emptyPrompts = prompts.flatMap((prompt, index) => prompt ? [] : [index + 1]);
    const oversizedPrompts = prompts.flatMap((prompt, index) => prompt.length > 2000 ? [`${index + 1} (${prompt.length.toLocaleString("fa-IR")} نویسه)`] : []);
    if (emptyPrompts.length || oversizedPrompts.length) {
      const problems = [];
      if (emptyPrompts.length) problems.push(`پرامپت‌های خالی: ${emptyPrompts.join("، ")}`);
      if (oversizedPrompts.length) problems.push(`بیش از ۲۰۰۰ نویسه: ${oversizedPrompts.join("، ")}`);
      setStatus(generationStatus, `پرامپت‌ها ارسال نشدند. ${problems.join("؛ ")}. متن‌ها را اصلاح کن.`, "error");
      return;
    }

    generating = true;
    imageBatchStarted = true;
    generatedImageIds = [];
    generatedImageFolderSaved = false;
    generatedImageFolderForm.hidden = true;
    window.imageStudioWizard?.setImageFolderPending(true, "در حال ساخت عکس‌ها…");
    previewGrid.replaceChildren();
    previewResult.hidden = true;
    previewEmpty.hidden = false;
    previewCaption.textContent = "";

    const [width, height] = resolution.value.split("x").map(Number);
    try {
      const sceneReferences = window.fullStyleWizard?.getSceneReferences() || {};
      const locationReference = await serializeSceneReference(sceneReferences.location, "لوکیشن");
      const humanModelReference = await serializeSceneReference(sceneReferences.humanModel, "مدل انسانی");
      const requestBody = JSON.stringify({
        name: imageName.value.trim(),
        category: imageCategory.value.trim(),
        mannequinId: humanModelReference ? null : mannequinSelect.value || null,
        locationReference,
        humanModelReference,
        prompts,
        individualProducts: plannedIndividualProducts.map(item => ({ category: item.category, item: item.item })),
        width,
        height,
        confirmPrompts: confirmPrompts.checked,
        confirmPaidGeneration: true
      });
      const responsePromise = fetch("/api/images/generate-batch", {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: requestBody
      });
      setStatus(generationStatus, `درخواست با ${prompts.length.toLocaleString("fa-IR")} پرامپت انگلیسی ارسال شد؛ ${prompts.length.toLocaleString("fa-IR")} عکس در حال ساخت است و همین‌جا نمایش داده می‌شود…`, "");
      generationStatus.scrollIntoView({ behavior: "smooth", block: "center" });
      const response = await responsePromise;
      const responseText = await response.text();
      let result = {};
      try { result = responseText ? JSON.parse(responseText) : {}; } catch { result = {}; }
      const images = Array.isArray(result.images) ? result.images : [];
      if (images.length) {
        renderResults(images);
        previewResult.scrollIntoView({ behavior: "smooth", block: "center" });
      }
      if (!response.ok || !result.success) {
        const validationDetails = result.errors && typeof result.errors === "object"
          ? Object.values(result.errors).flat().filter(Boolean).join(" ")
          : "";
        const details = result.error || result.detail || validationDetails || result.title || `سرور درخواست را با HTTP ${response.status} رد کرد.`;
        const partialStatus = images.length
          ? ` ${images.length} تصویر از ${expectedImageCount} تصویر ساخته و ذخیره شد و در همین صفحه نمایش داده می‌شود.`
          : " هیچ تصویری ساخته و ذخیره نشد.";
        setStatus(generationStatus, `ساخت مجموعه کامل نشد. ${details}${partialStatus}`, "error");
        if (!images.length) {
          imageBatchStarted = false;
          window.imageStudioWizard?.setImageFolderPending(false);
          generationStatus.scrollIntoView({ behavior: "smooth", block: "center" });
        }
        return;
      }

      if (images.length !== expectedImageCount) {
        if (!images.length) {
          imageBatchStarted = false;
          window.imageStudioWizard?.setImageFolderPending(false);
        }
        setStatus(generationStatus, `سرور موفقیت درخواست را اعلام کرد، اما ${images.length} تصویر از ${expectedImageCount} تصویر برگشت. پاسخ سرور را بررسی کن.`, "error");
        return;
      }

      setStatus(generationStatus, `هر ${images.length} تصویر ساخته شد؛ چهار تصویر ترکیبی و جفت‌های مستقل در کتابخانه ذخیره شدند. دسته‌بندی و نام محصول اصلی را در فرم زیر تأیید کن.`, "success");
    } catch (error) {
      const details = error instanceof Error ? error.message : "خطای نامشخص";
      setStatus(generationStatus, `پاسخی از سرور دریافت نشد و ساخت تصاویر تأیید نشد. اتصال را بررسی کن؛ جزئیات: ${details}`, "error");
      if (!generatedImageIds.length) {
        imageBatchStarted = false;
        window.imageStudioWizard?.setImageFolderPending(false);
      }
    } finally {
      generating = false;
    }
  };

  window.addEventListener("image-generation:requested", () => { void startImageGeneration(); });

  loadGallery().catch(error => setStatus(planStatus, error.message, "error"));
  loadPromptReferences();
})();
