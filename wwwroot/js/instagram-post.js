(() => {
  const form = document.querySelector("#caption-form");
  const select = document.querySelector("#caption-product-select");
  if (!form || !select) return;

  const button = document.querySelector("#caption-create-button");
  const status = document.querySelector("#caption-status");
  const preview = document.querySelector("#instagram-post-preview");
  const mainImage = document.querySelector("#post-main-image");
  const counter = document.querySelector("#post-image-counter");
  const previous = document.querySelector("#post-image-previous");
  const next = document.querySelector("#post-image-next");
  const postProduct = document.querySelector("#post-product-label");
  const captions = document.querySelector("#post-language-captions");
  const formatNote = document.querySelector("#post-format-note");
  const publishControls = document.querySelector("#instagram-publish-controls");
  const publishButton = document.querySelector("#instagram-publish-button");
  const publishStatus = document.querySelector("#instagram-publish-status");
  const publishConfirmation = document.querySelector("#confirm-instagram-publish");
  const publishLanguage = document.querySelector("#instagram-publish-language");
  const publishTypeOptions = document.querySelector("#instagram-publish-types");
  const publishTypeInputs = [...document.querySelectorAll('input[name="instagram-publish-type"]')];
  const reelOption = document.querySelector("#instagram-reel-option");
  const reelVideoWrap = document.querySelector("#instagram-reel-video-wrap");
  const reelVideoSelect = document.querySelector("#instagram-reel-video");
  const reelFeedWrap = document.querySelector("#instagram-reel-feed-wrap");
  const reelShareToFeed = document.querySelector("#instagram-reel-share-feed");
  const publishTypesNote = document.querySelector("#instagram-publish-types-note");
  const publishMode = document.querySelector("#instagram-publish-mode");
  const scheduleWrap = document.querySelector("#instagram-schedule-time-wrap");
  const scheduleTime = document.querySelector("#instagram-schedule-time");
  const previewNote = document.querySelector("#post-preview-note");
  const confirmCaptionApi = document.querySelector("#confirm-caption-api");
  let choices = [];
  let post = null;
  let selectedImageOverride = null;
  let imageIndex = 0;
  let captionGeneration = 0;
  let captionBusy = false;
  let publishing = false;

  const imageSignature = choice => choice?.images?.map(image => image.url).join("|") || "";

  const languageNames = { fa: "فارسی", en: "English", ar: "العربية" };
  const publishTypeNames = { post: "پست فید", story: "استوری", reel: "ریلز" };

  const setStatus = (message, kind = "") => {
    status.textContent = message;
    status.className = "status-message" + (kind ? ` is-${kind}` : "");
  };
  const setPublishStatus = (message, kind = "") => {
    publishStatus.textContent = message;
    publishStatus.className = "status-message" + (kind ? ` is-${kind}` : "");
  };

  const loadProducts = async () => {
    const response = await fetch("/api/library", { headers: { Accept: "application/json" } });
    if (!response.ok) throw new Error("گرفتن فهرست محصولات ناموفق بود.");
    const categories = await response.json();
    const selectedChoice = select.value === "" ? null : choices[Number(select.value)];
    const selectedKey = selectedChoice ? `${selectedChoice.category}\u0000${selectedChoice.product}` : null;
    const selectedImagesSignature = imageSignature(selectedChoice);
    choices = categories.flatMap(category => category.products.map(product => {
      const images = product.items.filter(item => item.mediaType === "image")
        .sort((a, b) => new Date(a.createdAtUtc) - new Date(b.createdAtUtc));
      const imageCount = images.length;
      const videoCount = product.items.filter(item => item.mediaType === "video").length;
      const videos = product.items.filter(item => item.mediaType === "video" && ["video/mp4", "video/quicktime"].includes(item.contentType))
        .sort((a, b) => new Date(b.createdAtUtc) - new Date(a.createdAtUtc));
      return { category: category.name, product: product.name, images: images.slice(0, 4), videos, imageCount, videoCount, canCreatePost: imageCount >= 4 };
    }));

    select.replaceChildren();
    const first = document.createElement("option");
    first.value = "";
    first.textContent = choices.length ? "یک دسته و محصول را انتخاب کن" : "هنوز محصولی در کتابخانه نیست";
    select.append(first);
    categories.forEach(category => {
      const group = document.createElement("optgroup");
      group.label = category.name;
      category.products.forEach(product => {
        const index = choices.findIndex(choice => choice.category === category.name && choice.product === product.name);
        const choice = choices[index];
        const option = document.createElement("option");
        option.value = String(index);
        option.disabled = !choice.canCreatePost;
        option.textContent = `${product.name} · ${choice.imageCount} عکس · ${choice.videoCount} فیلم${choice.canCreatePost ? "" : " · حداقل ۴ عکس لازم است"}`;
        group.append(option);
      });
      select.append(group);
    });
    const restoredIndex = selectedKey === null ? -1 : choices.findIndex(choice => `${choice.category}\u0000${choice.product}` === selectedKey && choice.canCreatePost);
    if (restoredIndex >= 0) {
      select.value = String(restoredIndex);
      if (imageSignature(choices[restoredIndex]) !== selectedImagesSignature) {
        select.dispatchEvent(new Event("change"));
        return;
      }
    }
    if (post?.draftId) updatePublishTypeOptions();
    updateCaptionButton();
  };

  const updateCaptionButton = () => {
    const choice = select.value === "" ? null : choices[Number(select.value)];
    const reason = captionBusy
      ? "در حال ساخت کپشن…"
      : selectedImageOverride
        ? selectedImageOverride.images.length < 1
          ? "ابتدا یک عکس انتخاب کن"
          : selectedImageOverride.images.length > 20
            ? "حداکثر ۲۰ عکس انتخاب کن"
            : ""
        : !choice
          ? "ابتدا محصول را انتخاب کن"
          : !choice.canCreatePost
            ? "برای ساخت کپشن، محصول باید حداقل ۴ عکس داشته باشد"
            : "";
    button.disabled = Boolean(reason);
    button.textContent = reason || "ساخت پیش‌نمایش پست";
  };

  select.addEventListener("change", () => {
    selectedImageOverride = null;
    select.required = true;
    captionBusy = false;
    captionGeneration++;
    updateCaptionButton();
    const choice = select.value === "" ? null : choices[Number(select.value)];
    if (choice && !choice.canCreatePost) {
      setStatus("برای ساخت پیش‌نمایش پست اینستاگرام، این محصول باید دست‌کم چهار عکس داشته باشد. فیلم‌ها در فهرست دیده می‌شوند اما در این مسیر پست استفاده نمی‌شوند.", "error");
    } else if (choice) {
      renderSelectionPreview(choice);
      if (confirmCaptionApi.checked) {
        setStatus("تصویرهای انتخاب‌شده نمایش داده شدند؛ در حال ساخت کپشن متناسب با پرامپت‌های همین محصول…");
        form.requestSubmit();
      } else {
        setStatus("پیش‌نمایش تصویرها به‌روز شد. برای ساخت کپشن متناسب با همین محصول، تأیید درخواست مدل را فعال کن.");
      }
    } else {
      setStatus("");
    }
  });

  confirmCaptionApi.addEventListener("change", () => {
    if (confirmCaptionApi.checked && (select.value !== "" || selectedImageOverride)) form.requestSubmit();
  });

  window.addEventListener("instagram-post:use-selected-images", event => {
    const images = Array.isArray(event.detail?.images) ? event.detail.images : [];
    if (images.length < 1 || images.length > 20) {
      setStatus("برای پیش‌نمایش یک پست بین ۱ تا ۲۰ عکس انتخاب کن.", "error");
      return;
    }
    const categories = [...new Set(images.map(image => image.category).filter(Boolean))];
    const products = [...new Set(images.map(image => image.name).filter(Boolean))];
    selectedImageOverride = {
      category: categories.join("، ").slice(0, 80) || "انتخاب‌شده",
      product: products.join("، ").slice(0, 120) || "عکس‌های انتخاب‌شده",
      imageIds: images.map(image => image.id),
      images: images.map(image => ({ ...image, width: image.width || 1080, height: image.height || 1350 }))
    };
    select.required = false;
    select.value = "";
    captionGeneration++;
    renderSelectionPreview(selectedImageOverride);
    setStatus(`${images.length.toLocaleString("fa-IR")} عکس انتخاب‌شده در پیش‌نمایش Instagram قرار گرفت. برای ساخت کپشن، تأیید درخواست مدل را فعال کن.`, "success");
    window.imageStudioWizard?.unlockAndGo(5);
    preview.scrollIntoView({ behavior: "smooth", block: "start" });
    updateCaptionButton();
    if (confirmCaptionApi.checked) form.requestSubmit();
  });

  window.addEventListener("generated-images:open-preview", () => {
    const images = Array.isArray(window.imageStudioSelectedInstagramImages)
      ? window.imageStudioSelectedInstagramImages
      : [];
    if (images.length) {
      window.dispatchEvent(new CustomEvent("instagram-post:use-selected-images", { detail: { images } }));
    } else if (selectedImageOverride) {
      selectedImageOverride = null;
      select.required = true;
      select.value = "";
      captionGeneration++;
      post = null;
      preview.hidden = true;
      publishControls.hidden = true;
      captions.replaceChildren();
      updateCaptionButton();
      setStatus("هیچ عکسی تیک نخورده بود؛ عکس‌های بدون تیک حذف شدند و پیش‌نمایش قبلی پاک شد.", "error");
    }
  });

  window.addEventListener("generated-image:refined", event => {
    const updatedImage = event.detail?.image;
    if (!updatedImage?.id) return;
    if (selectedImageOverride) {
      const selectedImageIndex = selectedImageOverride.images.findIndex(image => image.id === updatedImage.id);
      if (selectedImageIndex < 0) return;
      Object.assign(selectedImageOverride.images[selectedImageIndex], updatedImage);
      captionGeneration++;
      renderSelectionPreview(selectedImageOverride, selectedImageIndex);
      setStatus("همان جایگاه پیش‌نمایش با عکس اصلاح‌شده به‌روز شد؛ برای هماهنگ‌کردن کپشن با پرامپت تازه، کپشن را دوباره بساز.", "success");
      return;
    }

    const postImageIndex = post?.images?.findIndex(image => image.id === updatedImage.id) ?? -1;
    if (postImageIndex < 0) return;
    Object.assign(post.images[postImageIndex], { url: updatedImage.url, width: updatedImage.width, height: updatedImage.height });
    imageIndex = postImageIndex;
    captions.replaceChildren();
    publishControls.hidden = true;
    publishConfirmation.checked = false;
    post.package = { ...post.package, altTexts: [] };
    if (!post.publishedAtUtc && !post.scheduledForUtc) post.draftId = null;
    renderImage();
    previewNote.textContent = "عکس اصلاح‌شده در همان جایگاه پیش‌نمایش نمایش داده شد. برای هماهنگی کپشن و جلوگیری از انتشار نسخهٔ قبلی، کپشن را دوباره بساز.";
    captionGeneration++;
    updatePublishButtonState();
    setStatus("همان جایگاه پیش‌نمایش با عکس اصلاح‌شده به‌روز شد؛ کپشن قبلی پاک شد تا دوباره ساخته شود.", "success");
  });

  const renderSelectionPreview = (choice, imageIndexToShow = 0) => {
    post = {
      category: choice.category,
      product: choice.product,
      images: choice.images.map(image => ({ id: image.id, url: image.url, width: image.width || 1080, height: image.height || 1350 })),
      package: { altTexts: [] }
    };
    imageIndex = Math.max(0, Math.min(imageIndexToShow, post.images.length - 1));
    postProduct.textContent = `${choice.category} / ${choice.product}`;
    formatNote.textContent = `پیش‌نمایش ${choice.category} / ${choice.product} · ${choice.images.length} عکس انتخاب شده`;
    captions.replaceChildren();
    publishControls.hidden = true;
    publishConfirmation.checked = false;
    updatePublishButtonState();
    publishStatus.textContent = "";
    previewNote.textContent = "تصویرها از انتخاب فعلی نمایش داده می‌شوند؛ کپشن پس از تأیید درخواست مدل ساخته خواهد شد.";
    preview.hidden = false;
    renderImage();
    window.imageStudioWizard?.unlock(5);
  };

  const renderImage = () => {
    if (!post?.images?.length) return;
    const image = post.images[imageIndex];
    mainImage.src = image.url;
    const faAlt = post.package.altTexts?.[imageIndex]?.fa;
    mainImage.alt = faAlt || `${post.category}، ${post.product}`;
    counter.textContent = `${(imageIndex + 1).toLocaleString("fa-IR")} / ${post.images.length.toLocaleString("fa-IR")}`;
    previous.disabled = post.images.length < 2;
    next.disabled = post.images.length < 2;
    previous.textContent = previous.disabled ? "عکس قبلی نیست" : "‹";
    next.textContent = next.disabled ? "عکس دیگری نیست" : "›";
    previous.setAttribute("aria-label", previous.disabled ? "عکس قبلی وجود ندارد؛ فقط یک عکس در پست است" : "عکس قبلی");
    next.setAttribute("aria-label", next.disabled ? "عکس دیگری وجود ندارد؛ فقط یک عکس در پست است" : "عکس بعدی");
  };

  const appendLanguage = (key, packageData) => {
    const section = document.createElement("section");
    section.className = "post-language-block";
    section.lang = key;
    section.dir = key === "en" ? "ltr" : "rtl";
    const heading = document.createElement("h4");
    heading.textContent = languageNames[key];
    const caption = document.createElement("p");
    caption.className = "post-caption-text";
    caption.textContent = packageData.captions[key];
    const cta = document.createElement("p");
    cta.className = "post-cta-text";
    cta.textContent = packageData.callsToAction?.[key] || "";
    const tags = document.createElement("p");
    tags.className = "post-hashtags";
    tags.textContent = packageData.hashtags?.[key]?.join(" ") || "";
    const copy = document.createElement("button");
    copy.className = "copy-caption-button";
    copy.type = "button";
    copy.textContent = "کپی کپشن و هشتگ‌ها";
    copy.addEventListener("click", async () => {
      try {
        await navigator.clipboard.writeText([caption.textContent, cta.textContent, tags.textContent].filter(Boolean).join("\n\n"));
        copy.textContent = "کپی شد";
      } catch {
        copy.textContent = "کپی خودکار در دسترس نیست";
      }
    });
    section.append(heading, caption);
    if (cta.textContent) section.append(cta);
    section.append(tags, copy);
    captions.append(section);
  };

  const renderPost = result => {
    post = result;
    const productMedia = choices.find(choice => choice.category === result.category && choice.product === result.product);
    post.availableVideos = productMedia?.videos || [];
    imageIndex = 0;
    postProduct.textContent = `${result.category} / ${result.product}`;
    formatNote.textContent = result.package.postFormatFa || "پست چندعکسی محصول";
    captions.replaceChildren();
    ["fa", "en", "ar"].forEach(key => appendLanguage(key, result.package));
    publishControls.hidden = true;
    publishConfirmation.checked = false;
    publishButton.disabled = true;
    publishStatus.textContent = "";
    if (result.scheduledForUtc) {
      previewNote.textContent = `Ù¾Ø³Øª Ø¯Ø± Buffer Ø¨Ø±Ø§ÛŒ ${new Intl.DateTimeFormat("fa-IR", { dateStyle: "medium", timeStyle: "short" }).format(new Date(result.scheduledForUtc))} Ø²Ù…Ø§Ù†â€ŒØ¨Ù†Ø¯ÛŒ Ø´Ø¯Ù‡ Ø§Ø³Øª.`;
    } else if (result.publishedAtUtc && result.instagramMediaId?.startsWith("buffer:")) {
      previewNote.textContent = `Ù¾Ø³Øª Ø¨Ù‡ Buffer Ø§Ø±Ø³Ø§Ù„ Ø´Ø¯. Ø´Ù†Ø§Ø³Ù‡: ${result.instagramMediaId.slice(7)}`;
    } else if (result.publishedAtUtc) {
      previewNote.textContent = `این پست در ${new Intl.DateTimeFormat("fa-IR", { dateStyle: "medium", timeStyle: "short" }).format(new Date(result.publishedAtUtc))} منتشر شده است.`;
    } else if (result.publishingOutcomeUnknown) {
      post.publishOutcomeUnknown = true;
      previewNote.textContent = "نتیجهٔ انتشار نامشخص است. پیش از تلاش دوباره وضعیت پست را در Instagram یا Buffer بررسی کنید تا نسخهٔ تکراری منتشر نشود.";
    } else if (preview.dataset.instagramConfigured === "true" && result.canPublish !== false) {
      publishControls.hidden = false;
      if (publishMode?.closest(".metadata-field")) publishMode.closest(".metadata-field").hidden = preview.dataset.instagramProvider !== "Buffer";
      updatePublishTypeOptions();
      previewNote.textContent = "پیش‌نویس آماده است؛ انتشار فقط پس از انتخاب زبان، تأیید و زدن دکمه انجام می‌شود.";
    } else {
      const setupMessage = preview.dataset.instagramConfigurationMessage || "تنظیمات اتصال را کامل کن: ";
      previewNote.replaceChildren(document.createTextNode(setupMessage));
      const settingsLink = document.createElement("a");
      settingsLink.href = "/Settings";
      settingsLink.textContent = "تنظیمات اتصال اینستاگرام";
      previewNote.append(settingsLink);
    }
    updatePublishButtonState();
    preview.hidden = false;
    renderImage();
    window.imageStudioWizard?.unlock(5);
    preview.scrollIntoView({ behavior: "smooth", block: "start" });
  };

  const updatePublishTypeOptions = () => {
    const isBuffer = preview.dataset.instagramProvider === "Buffer";
    const supportsPublishTypes = isBuffer || preview.dataset.instagramProvider === "Meta";
    if (publishTypeOptions) publishTypeOptions.hidden = !supportsPublishTypes;
    const videos = post?.availableVideos || [];
    if (reelOption) reelOption.hidden = !supportsPublishTypes;
    const reelInput = publishTypeInputs.find(input => input.value === "reel");
    if (reelInput) reelInput.disabled = !supportsPublishTypes || videos.length === 0;
    if (publishTypesNote) publishTypesNote.textContent = isBuffer
      ? videos.length
        ? "قالب‌های انتخاب‌شده جداگانه در Buffer ثبت می‌شوند. ریلز با ویدئوی انتخابی ساخته می‌شود."
        : "قالب‌های انتخاب‌شده جداگانه در Buffer ثبت می‌شوند. برای فعال‌شدن ریلز، یک ویدئو به همین محصول اضافه کن."
      : videos.length
        ? "قالب‌های انتخاب‌شده جداگانه با Meta منتشر می‌شوند. استوری فقط یک عکس از مجموعه می‌گیرد و کپشن ندارد؛ انتشار استوری به حساب Business نیاز دارد."
        : "قالب‌های انتخاب‌شده جداگانه با Meta منتشر می‌شوند. استوری فقط یک عکس از مجموعه می‌گیرد و کپشن ندارد؛ انتشار استوری به حساب Business نیاز دارد. برای ریلز، یک ویدئو به همین محصول اضافه کن.";
    if (reelVideoSelect) {
      const selected = reelVideoSelect.value;
      reelVideoSelect.replaceChildren();
      videos.forEach(video => {
        const option = document.createElement("option");
        option.value = video.url;
        option.textContent = `${video.name} · ${video.durationSeconds || ""} ثانیه`;
        reelVideoSelect.append(option);
      });
      if (videos.some(video => video.url === selected)) reelVideoSelect.value = selected;
    }
    const reelSelected = supportsPublishTypes && !!reelInput?.checked;
    if (reelVideoWrap) reelVideoWrap.hidden = !reelSelected || videos.length === 0;
    if (reelFeedWrap) reelFeedWrap.hidden = !reelSelected;
    updatePublishButtonState();
  };

  const selectedPublishTypes = () => publishTypeInputs
    .filter(input => input.checked && !input.disabled)
    .map(input => input.value);

  const updatePublishButtonState = () => {
    const types = selectedPublishTypes();
    const reelNeedsVideo = types.includes("reel") && !(post?.availableVideos?.length);
    const reason = publishing
      ? publishMode?.value === "schedule" ? "در حال زمان‌بندی…" : "در حال انتشار…"
      : post?.publishedAtUtc
        ? "این پست قبلاً منتشر شده"
        : post?.scheduledForUtc
          ? "این پست زمان‌بندی شده"
          : post?.publishOutcomeUnknown
            ? "وضعیت انتشار نامشخص است؛ ابتدا وضعیت را بررسی کن"
            : !post?.draftId
              ? "ابتدا پیش‌نمایش پست را بساز"
              : !publishConfirmation.checked
                ? "برای انتشار، تیک تأیید را بزن"
                : types.length === 0
                  ? "یک قالب انتشار را انتخاب کن"
                  : reelNeedsVideo
                    ? "برای ریلز، ویدئویی از همین محصول انتخاب کن"
                    : "";
    publishButton.disabled = Boolean(reason);
    publishButton.textContent = reason || (publishMode?.value === "schedule" ? "مرحلهٔ بعد: زمان‌بندی پست" : "مرحلهٔ بعد: انتشار پست");
  };

  previous.addEventListener("click", () => {
    if (!post?.images?.length) return;
    imageIndex = (imageIndex - 1 + post.images.length) % post.images.length;
    renderImage();
  });

  publishConfirmation.addEventListener("change", updatePublishButtonState);
  publishTypeInputs.forEach(input => input.addEventListener("change", updatePublishTypeOptions));
  reelVideoSelect?.addEventListener("change", updatePublishButtonState);
  publishMode?.addEventListener("change", () => {
    if (scheduleWrap) scheduleWrap.hidden = publishMode.value !== "schedule";
    updatePublishButtonState();
  });

  publishButton.addEventListener("click", async () => {
    if (!post?.draftId || !publishConfirmation.checked || publishButton.disabled) return;
    const languageName = languageNames[publishLanguage.value];
    const schedule = publishMode?.value === "schedule";
    const dueAtUtc = schedule && scheduleTime?.value ? new Date(scheduleTime.value).toISOString() : null;
    const postTypes = selectedPublishTypes();
    if (!postTypes.length) {
      setPublishStatus("حداقل یک قالب انتشار انتخاب کن.", "error");
      return;
    }
    if (postTypes.includes("reel") && !reelVideoSelect?.value) {
      setPublishStatus("برای انتشار ریلز، ویدئویی از همین محصول انتخاب کن.", "error");
      return;
    }
    const selectedTypeNames = postTypes.map(type => publishTypeNames[type] || type).join("، ");
    if (schedule && (!dueAtUtc || new Date(dueAtUtc) <= new Date())) {
      setPublishStatus("زمان زمان‌بندی باید در آینده باشد.", "error");
      return;
    }
    if (!window.confirm(schedule
      ? `${selectedTypeNames} و کپشن ${languageName} در Buffer زمان‌بندی می‌شود. ادامه می‌دهی؟`
      : `${selectedTypeNames} با کپشن ${languageName} برای انتشار ارسال می‌شود. ادامه می‌دهی؟`)) return;

    publishing = true;
    updatePublishButtonState();
    setPublishStatus(schedule ? "در حال ارسال درخواست زمان‌بندی به Buffer…" : "در حال ارسال پست به Instagram…");
    let responseReceived = false;
    try {
      const response = await fetch(`/api/instagram-posts/${encodeURIComponent(post.draftId)}/publish`, {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify({
          language: publishLanguage.value,
          postTypes,
          videoFileName: postTypes.includes("reel") ? decodeURIComponent(new URL(reelVideoSelect.value, window.location.origin).pathname.split("/").pop()) : null,
          reelShouldShareToFeed: reelShareToFeed?.checked ?? true,
          confirmPublication: publishConfirmation.checked,
          schedule,
          dueAtUtc
        })
      });
      responseReceived = true;
      const result = await response.json();
      if (!response.ok || !result.success) {
        const error = new Error(result.error || `ارسال ناموفق بود (HTTP ${response.status}).`);
        error.outcomeUnknown = result.outcomeUnknown === true;
        throw error;
      }
      post.publishedAtUtc = result.publishedAtUtc;
      post.scheduledForUtc = result.scheduledForUtc;
      post.instagramMediaId = result.mediaId;
      const completionMessage = result.scheduledForUtc
        ? `قالب‌های ${selectedTypeNames} در Buffer برای ${new Intl.DateTimeFormat("fa-IR", { dateStyle: "medium", timeStyle: "short" }).format(new Date(result.scheduledForUtc))} زمان‌بندی شدند.`
        : result.provider === "Buffer"
          ? `قالب‌های ${selectedTypeNames} با موفقیت به Buffer ارسال شدند. شناسه: ${result.mediaId.slice(7)}`
          : `قالب‌های ${selectedTypeNames} با موفقیت در Instagram منتشر شدند. شناسه: ${result.mediaId}`;
      previewNote.textContent = completionMessage;
      publishControls.hidden = true;
      setPublishStatus(result.scheduledForUtc
        ? `قالب‌های ${selectedTypeNames} با موفقیت در Buffer زمان‌بندی شدند.`
        : result.provider === "Buffer" ? `قالب‌های ${selectedTypeNames} با موفقیت به Buffer ارسال شدند.` : `قالب‌های ${selectedTypeNames} با موفقیت در Instagram منتشر شدند.`, "success");
      window.imageStudioWizard?.finishPublish(true, completionMessage);
    } catch (error) {
      const outcomeUnknown = (error instanceof Error && (error.outcomeUnknown === true || error instanceof SyntaxError)) || !responseReceived;
      if (outcomeUnknown && post) post.publishOutcomeUnknown = true;
      const failureMessage = error instanceof Error ? error.message : "ارسال ناموفق بود؛ خطای غیرمنتظره رخ داد.";
      setPublishStatus(failureMessage, "error");
      updatePublishButtonState();
      window.imageStudioWizard?.finishPublish(false, failureMessage);
    } finally {
      publishing = false;
      updatePublishButtonState();
    }
  });
  next.addEventListener("click", () => {
    if (!post?.images?.length) return;
    imageIndex = (imageIndex + 1) % post.images.length;
    renderImage();
  });

  form.addEventListener("submit", async event => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    const choice = selectedImageOverride || (select.value === "" ? null : choices[Number(select.value)]);
    if (!choice) return;
    const requestId = ++captionGeneration;
    const choiceKey = `${choice.category}\u0000${choice.product}`;
    captionBusy = true;
    updateCaptionButton();
    setStatus(`در حال فرستادن ${choice.images?.length || choice.imageCount} پرامپت تصویرِ ${choice.category} / ${choice.product} به مدل و نوشتن کپشن…`);
    try {
      const response = await fetch("/api/instagram-posts/create", {
        method: "POST",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify({
          category: choice.category,
          product: choice.product,
          imageIds: choice.imageIds || null,
          confirmApiUse: document.querySelector("#confirm-caption-api").checked
        })
      });
      const result = await response.json();
      if (!response.ok || !result.success) throw new Error(result.error || `درخواست ناموفق بود (HTTP ${response.status}).`);
      const currentChoice = selectedImageOverride || (select.value === "" ? null : choices[Number(select.value)]);
      if (requestId !== captionGeneration || !currentChoice || `${currentChoice.category}\u0000${currentChoice.product}` !== choiceKey) return;
      renderPost(result);
      setStatus(`پیش‌نمایش ${choice.category} / ${choice.product} و کپشن‌های سه‌زبانه آماده شد.`, "success");
    } catch (error) {
      if (requestId === captionGeneration) setStatus(error instanceof Error ? error.message : "ساخت کپشن ناموفق بود.", "error");
    } finally {
      if (requestId === captionGeneration) {
        captionBusy = false;
        updateCaptionButton();
      }
    }
  });

  window.addEventListener("media-library:refresh", () => loadProducts().catch(error => setStatus(error.message, "error")));
  window.addEventListener("media-library:updated", () => loadProducts().catch(error => setStatus(error.message, "error")));
  loadProducts().catch(error => setStatus(error.message, "error"));
  fetch("/api/instagram-posts/latest", { headers: { Accept: "application/json" } })
    .then(response => response.status === 204 ? null : response.ok ? response.json() : Promise.reject(new Error("پیش‌نویس ذخیره‌شده بارگذاری نشد.")))
    .then(result => { if (result?.package && result.images?.length >= 1 && result.images?.length <= 20) renderPost(result); })
    .catch(error => setStatus(error.message, "error"));
})();
