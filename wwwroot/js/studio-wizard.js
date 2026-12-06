(() => {
  const nav = document.querySelector("#studio-wizard-nav");
  const panelsRoot = document.querySelector("#studio-wizard-panels");
  if (!nav || !panelsRoot) return;
  const wizardScreen = document.querySelector("#wizard-screen");
  const otherToolsNav = document.querySelector("#other-tools-nav");
  const otherToolViews = [...document.querySelectorAll(".other-tool-view")];

  const panels = [...panelsRoot.querySelectorAll("[data-wizard-panel]")];
  const steps = [...nav.querySelectorAll("[data-wizard-target]")];
  const progress = document.querySelector("#wizard-progress-fill");
  let current = 1;
  let unlocked = 1;
  let firstStepComplete = false;
  let imageFolderPending = false;
  let imageFolderPendingReason = "ابتدا دسته و نام محصول را ذخیره کن";
  let generationAdvanceBusy = false;
  let generationNextButton = null;

  const setStepDisabled = (button, disabled, reason = "") => {
    const label = button.querySelector("strong");
    button.disabled = disabled;
    if (!label) return;
    const readyLabel = label.dataset.readyLabel || label.textContent;
    label.dataset.readyLabel = readyLabel;
    label.textContent = disabled ? `${readyLabel} · ${reason}` : readyLabel;
  };

  const updateGenerationNextButton = () => {
    if (!generationNextButton) return;
    generationNextButton.disabled = generationAdvanceBusy || imageFolderPending;
    generationNextButton.textContent = generationAdvanceBusy
      ? "در حال پاک‌سازی عکس‌های بدون تیک…"
      : imageFolderPending
        ? imageFolderPendingReason
        : "مرحلهٔ بعدی: ساخت فیلم";
  };

  const panelFor = step => panels.find(panel => Number(panel.dataset.wizardPanel) === step);
  const update = () => {
    panels.forEach(panel => {
      const active = Number(panel.dataset.wizardPanel) === current;
      panel.hidden = !active;
      panel.classList.toggle("is-active", active);
    });
    steps.forEach(button => {
      const step = Number(button.dataset.wizardTarget);
      const locked = step > unlocked;
      setStepDisabled(button, locked, `ابتدا گام ${Math.max(1, step - 1).toLocaleString("fa-IR")} را کامل کن`);
      button.classList.toggle("is-current", step === current);
      button.classList.toggle("is-complete", step < current);
      if (step === current) button.setAttribute("aria-current", "step");
      else button.removeAttribute("aria-current");
    });
    if (progress) progress.style.width = `${((current - 1) / (panels.length - 1)) * 100}%`;
  };

  const goTo = (step, skipImageSelectionCommit = false) => {
    if (!firstStepComplete && step !== 1) return;
    if (!panelFor(step) || step < 1 || step > unlocked) return;
    if (current === 3 && step >= 4 && imageFolderPending) {
      const folderStatus = document.querySelector("#generated-image-folder-status");
      if (folderStatus) {
        folderStatus.textContent = "ابتدا دسته و نام محصول را در فرم ذخیره کن تا بتوانی به گام بعد بروی.";
        folderStatus.className = "status-message is-error";
        folderStatus.scrollIntoView({ behavior: "smooth", block: "center" });
      }
      return;
    }
    if (current === 3 && step >= 4 && !skipImageSelectionCommit) {
      const beforeAdvance = new CustomEvent("generated-images:before-advance", {
        cancelable: true,
        detail: {
          targetStep: step,
          proceed: () => goTo(step, true),
          setBusy: busy => {
            generationAdvanceBusy = Boolean(busy);
            updateGenerationNextButton();
            const targetStepButton = steps.find(button => Number(button.dataset.wizardTarget) === step);
            if (targetStepButton) setStepDisabled(targetStepButton, Boolean(busy) || unlocked < step,
              busy ? "در حال پاک‌سازی عکس‌های بدون تیک" : `ابتدا گام ${Math.max(1, step - 1).toLocaleString("fa-IR")} را کامل کن`);
          }
        }
      });
      if (!window.dispatchEvent(beforeAdvance)) return;
    }
    const previousStep = current;
    current = step;
    update();
    nav.scrollIntoView({ behavior: "smooth", block: "start" });
    if (step === 5 && previousStep !== 5) window.dispatchEvent(new Event("generated-images:open-preview"));
  };

  const unlockAndGo = step => {
    if (!firstStepComplete) {
      if (step !== 2 || current !== 1) return;
      firstStepComplete = true;
    }
    unlocked = Math.max(unlocked, Math.min(step, panels.length));
    update();
    goTo(step);
  };

  const unlock = step => {
    if (!firstStepComplete) return;
    unlocked = Math.max(unlocked, Math.min(step, panels.length));
    update();
  };

  const addFooter = (panel, buttons) => {
    const footer = document.createElement("div");
    footer.className = "wizard-footer";
    for (const button of buttons) footer.append(button);
    panel.append(footer);
  };

  const button = (label, className, action) => {
    const element = document.createElement("button");
    element.type = "button";
    element.className = className;
    element.textContent = label;
    element.addEventListener("click", action);
    return element;
  };

  const firstPanel = panelFor(1);
  const promptPanel = panelFor(2);
  const generationPanel = panelFor(3);
  const videoPanel = panelFor(4);
  const previewPanel = panelFor(5);

  const workspace = document.querySelector(".workspace-grid");
  const generatedPreview = workspace?.querySelector(".preview-card");
  const promptReview = document.querySelector("#prompt-review");
  const generationStatus = document.querySelector("#status-message");
  const videoStudio = document.querySelector("#video-studio");
  const library = document.querySelector(".library-section");
  const captionStudio = library?.querySelector(".caption-studio");
  const imageLibraryView = document.querySelector("#other-tool-library");
  const promptForm = document.querySelector("#prompt-plan-form");
  const planButton = document.querySelector("#plan-button");
  const promptConfirmation = document.querySelector("#confirm-prompts");
  const useExistingImageMedia = document.querySelector("#use-existing-image-media");
  const useExistingVideoMedia = document.querySelector("#use-existing-video-media");
  const imageGenerationStatus = document.querySelector("#status-message");
  const videoGenerationStatus = document.querySelector("#video-status-message");

  if (workspace && firstPanel) firstPanel.append(workspace);
  if (generatedPreview && generationPanel) generationPanel.append(generatedPreview);
  if (promptReview && promptPanel) promptPanel.append(promptReview);
  if (generationStatus && generationPanel) generationPanel.append(generationStatus);
  if (videoStudio && videoPanel) videoPanel.append(videoStudio);
  if (library && imageLibraryView) imageLibraryView.append(library);
  if (captionStudio && previewPanel) previewPanel.append(captionStudio);

  if (promptForm && planButton) {
    const label = planButton.querySelector(".button-label");
    if (label) label.textContent = "بعدی: ساخت پرامپت‌ها";
    const previous = button("مرحلهٔ قبلی", "secondary-button", () => {});
    previous.disabled = true;
    previous.textContent = "مرحلهٔ قبلی در دسترس نیست؛ این گام اول است";
    addFooter(promptForm, [previous, planButton]);
  }

  if (promptPanel) {
    const next = button("تأیید و ساخت تصاویر", "primary-button", () => {
      if (!promptConfirmation?.checked) return;
      unlockAndGo(3);
      window.dispatchEvent(new Event("image-generation:requested"));
    });
    const updatePromptNext = () => {
      next.disabled = !promptConfirmation?.checked;
      next.textContent = next.disabled
        ? "برای ادامه، پرامپت‌ها را تأیید کن"
        : useExistingImageMedia?.checked ? "تأیید و ادامه با تصاویر ذخیره‌شده" : "تأیید و ساخت تصاویر";
    };
    updatePromptNext();
    promptConfirmation?.addEventListener("change", updatePromptNext);
    useExistingImageMedia?.addEventListener("change", () => {
      updatePromptNext();
    });
    addFooter(promptPanel, [
      button("مرحلهٔ قبلی: توضیح محصول", "secondary-button", () => goTo(1)),
      next
    ]);
  }

  if (generationPanel) {
    generationNextButton = button("مرحلهٔ بعدی: ساخت فیلم", "primary-button", () => {
      if (imageFolderPending) {
        const folderStatus = document.querySelector("#generated-image-folder-status");
        if (folderStatus) {
          folderStatus.textContent = "ابتدا دسته‌بندی و نام محصول را ذخیره کن تا تصویرها در پیش‌نمایش پست پیدا شوند.";
          folderStatus.className = "status-message is-error";
          folderStatus.scrollIntoView({ behavior: "smooth", block: "center" });
        }
        return;
      }
      if (useExistingImageMedia?.checked && imageGenerationStatus) {
        imageGenerationStatus.textContent = "ساخت تصویر رد شد؛ از رسانه‌های ذخیره‌شده استفاده کن.";
        imageGenerationStatus.className = "status-message is-success";
      }
      unlockAndGo(4);
    });
    updateGenerationNextButton();
    addFooter(generationPanel, [
      button("مرحلهٔ قبلی: پرامپت‌ها", "secondary-button", () => goTo(2)),
      generationNextButton
    ]);
  }

  if (videoPanel) {
    addFooter(videoPanel, [
      button("مرحلهٔ قبلی: ساخت تصاویر", "secondary-button", () => goTo(3)),
      button("مرحلهٔ بعدی: پیش‌نمایش پست", "primary-button", () => {
        if (useExistingVideoMedia?.checked && videoGenerationStatus) {
          videoGenerationStatus.textContent = "ساخت فیلم رد شد؛ از فیلم‌های ذخیره‌شده استفاده کن.";
          videoGenerationStatus.className = "status-message is-success";
        }
        unlockAndGo(5);
      })
    ]);
  }

  if (previewPanel) {
    addFooter(previewPanel, [
      button("مرحلهٔ قبلی: ساخت فیلم", "secondary-button", () => goTo(4))
    ]);
  }

  steps.forEach(button => button.addEventListener("click", () => goTo(Number(button.dataset.wizardTarget))));
  document.querySelector("#wizard-result-preview")?.addEventListener("click", () => goTo(5));
  document.querySelector("#wizard-result-start")?.addEventListener("click", () => {
    firstStepComplete = false;
    unlocked = 1;
    current = 1;
    update();
    nav.scrollIntoView({ behavior: "smooth", block: "start" });
  });
  document.querySelectorAll('.navbar-nav a[href*="mediaUpload="]').forEach(link => link.addEventListener("click", event => {
    if (!firstStepComplete) {
      event.preventDefault();
      const message = document.querySelector("#plan-status-message");
      if (message) {
        message.textContent = "برای رفتن به بخش رسانه‌ها، ابتدا گام اول را کامل و پرامپت‌ها را بساز.";
        message.className = "status-message is-error";
      }
      goTo(1);
      return;
    }
    event.preventDefault();
    const targetView = document.querySelector("#other-tool-library");
    if (wizardScreen) wizardScreen.hidden = true;
    if (otherToolsNav) otherToolsNav.hidden = true;
    otherToolViews.forEach(view => { view.hidden = view !== targetView; });
    requestAnimationFrame(() => document.querySelector("#upload-form")?.scrollIntoView({ behavior: "smooth", block: "start" }));
  }));
  otherToolsNav?.querySelectorAll("[data-open-tool]").forEach(link => link.addEventListener("click", event => {
    event.preventDefault();
    const targetId = link.dataset.openTool;
    const targetView = otherToolViews.find(view => view.id === targetId);
    if (!targetView) return;
    if (wizardScreen) wizardScreen.hidden = true;
    otherToolsNav.hidden = true;
    otherToolViews.forEach(view => { view.hidden = view !== targetView; });
    targetView.scrollIntoView({ behavior: "smooth", block: "start" });
  }));
  otherToolViews.forEach(view => view.querySelector(".return-to-wizard")?.addEventListener("click", () => {
    view.hidden = true;
    if (wizardScreen) wizardScreen.hidden = false;
    if (otherToolsNav) otherToolsNav.hidden = false;
    nav.scrollIntoView({ behavior: "smooth", block: "start" });
  }));

  const resultTitle = document.querySelector("#wizard-result-title");
  const resultMessage = document.querySelector("#wizard-result-message");
  const resultIcon = document.querySelector("#wizard-result-icon");

  window.imageStudioWizard = {
    goTo,
    unlock,
    unlockAndGo,
    setImageFolderPending(pending, reason) {
      imageFolderPending = Boolean(pending);
      if (pending && reason) imageFolderPendingReason = reason;
      updateGenerationNextButton();
    },
    finishPublish(success, message) {
      if (resultTitle) resultTitle.textContent = success ? "پست با موفقیت ارسال شد" : "ارسال پست ناموفق بود";
      if (resultMessage) resultMessage.textContent = message;
      if (resultIcon) {
        resultIcon.textContent = success ? "✓" : "!";
        resultIcon.classList.toggle("is-success", success);
        resultIcon.classList.toggle("is-error", !success);
      }
      unlockAndGo(6);
    }
  };

  update();

  const uploadKind = new URLSearchParams(window.location.search).get("mediaUpload");
  if ((uploadKind === "image" || uploadKind === "video") && !firstStepComplete) {
    const message = document.querySelector("#plan-status-message");
    if (message) {
      message.textContent = "برای رفتن به بخش رسانه‌ها، ابتدا گام اول را کامل و پرامپت‌ها را بساز.";
      message.className = "status-message is-error";
    }
  }
})();
