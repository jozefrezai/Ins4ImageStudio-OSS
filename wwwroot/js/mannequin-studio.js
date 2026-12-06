(() => {
  const select = document.querySelector("#mannequin-select");
  const preview = document.querySelector("#selected-mannequin-preview");
  const previewImage = document.querySelector("#selected-mannequin-image");
  const previewName = document.querySelector("#selected-mannequin-name");
  const form = document.querySelector("#mannequin-upload-form");
  const nameInput = document.querySelector("#mannequin-upload-name");
  const imageInput = document.querySelector("#mannequin-upload-image");
  const uploadButton = document.querySelector("#mannequin-upload-button");
  const uploadButtonDefaultText = uploadButton?.textContent || "افزودن مانکن";
  const uploadStatus = document.querySelector("#mannequin-upload-status");
  const list = document.querySelector("#mannequin-library-list");
  const count = document.querySelector("#mannequin-count");
  if (!select || !form || !list) return;

  let mannequins = [];

  const setStatus = (message, type = "") => {
    uploadStatus.textContent = message;
    uploadStatus.className = "status-message" + (type ? ` is-${type}` : "");
  };

  const updateSelectedPreview = () => {
    const item = mannequins.find(mannequin => mannequin.id === select.value);
    preview.hidden = !item;
    if (item) {
      previewImage.src = item.url;
      previewName.textContent = item.name;
    } else {
      previewImage.removeAttribute("src");
      previewName.textContent = "";
    }
    window.dispatchEvent(new CustomEvent("mannequin:selection-changed", {
      detail: { id: item?.id || null, name: item?.name || null }
    }));
  };

  const renderLibrary = () => {
    const selectedId = select.value;
    select.replaceChildren();
    const emptyOption = document.createElement("option");
    emptyOption.value = "";
    emptyOption.textContent = mannequins.length ? "بدون مانکن مرجع" : "هنوز مانکنی ثبت نشده";
    select.append(emptyOption);
    mannequins.forEach(item => {
      const option = document.createElement("option");
      option.value = item.id;
      option.textContent = item.name;
      select.append(option);
    });
    if (mannequins.some(item => item.id === selectedId)) select.value = selectedId;
    count.textContent = `${mannequins.length.toLocaleString("fa-IR")} مانکن`;
    list.replaceChildren();
    if (!mannequins.length) {
      const message = document.createElement("p");
      message.className = "gallery-empty";
      message.textContent = "هنوز مانکنی اضافه نشده است.";
      list.append(message);
    } else {
      mannequins.forEach(item => {
        const card = document.createElement("article");
        card.className = "mannequin-card";
        const image = document.createElement("img");
        image.src = item.url;
        image.alt = item.name;
        image.loading = "lazy";
        const body = document.createElement("div");
        const title = document.createElement("strong");
        title.textContent = item.name;
        const choose = document.createElement("button");
        choose.type = "button";
        choose.className = "secondary-button";
        choose.textContent = select.value === item.id ? "مانکن انتخاب‌شده" : "انتخاب در گام اول";
        choose.disabled = select.value === item.id;
        choose.addEventListener("click", () => {
          select.value = item.id;
          select.dispatchEvent(new Event("change", { bubbles: true }));
          document.querySelector("#other-tool-library .return-to-wizard")?.click();
          window.setTimeout(() => document.querySelector("#prompt")?.scrollIntoView({ behavior: "smooth", block: "center" }), 120);
        });
        body.append(title, choose);
        card.append(image, body);
        list.append(card);
      });
    }
    updateSelectedPreview();
  };

  const loadMannequins = async () => {
    const response = await fetch("/api/mannequins", { headers: { Accept: "application/json" } });
    if (!response.ok) throw new Error("گرفتن فهرست مانکن‌ها ناموفق بود.");
    mannequins = await response.json();
    renderLibrary();
  };

  select.addEventListener("change", () => {
    updateSelectedPreview();
    renderLibrary();
  });

  form.addEventListener("submit", async event => {
    event.preventDefault();
    if (!form.reportValidity()) return;
    uploadButton.disabled = true;
    uploadButton.textContent = "در حال ذخیرهٔ عکس مانکن…";
    uploadButton.classList.add("is-loading");
    setStatus("در حال ذخیرهٔ عکس مانکن…");
    try {
      const body = new FormData();
      body.set("name", nameInput.value.trim());
      body.set("image", imageInput.files[0]);
      const response = await fetch("/api/mannequins", { method: "POST", body, headers: { Accept: "application/json" } });
      const result = await response.json();
      if (!response.ok || !result.success) throw new Error(result.error || `ذخیره ناموفق بود (HTTP ${response.status}).`);
      await loadMannequins();
      select.value = result.id;
      select.dispatchEvent(new Event("change", { bubbles: true }));
      form.reset();
      setStatus(`«${result.name}» به کتابخانه اضافه و برای گام اول انتخاب شد.`, "success");
    } catch (error) {
      setStatus(error instanceof Error ? error.message : "ذخیرهٔ مانکن ناموفق بود.", "error");
    } finally {
      uploadButton.disabled = false;
      uploadButton.textContent = uploadButtonDefaultText;
      uploadButton.classList.remove("is-loading");
    }
  });

  loadMannequins().catch(error => {
    list.textContent = error.message;
    setStatus(error.message, "error");
  });
})();
