(() => {
  const enabled = document.querySelector("#full-style-enabled");
  const editor = document.querySelector("#full-style-editor");
  const list = document.querySelector("#full-style-categories");
  if (!enabled || !editor || !list) return;

  const categories = [
    { name: "لباس‌ها", types: ["مانتو", "کت", "پالتو", "بارانی", "ترنچ‌کت", "ژاکت", "بلیزر", "وست", "شومیز", "بلوز", "تاپ", "تی‌شرت", "کراپ‌تاپ", "تونیک", "پلیور", "هودی", "سویشرت", "لباس مجلسی", "پیراهن", "سارافون", "دامن", "شلوار", "جین", "لگ", "شلوارک", "سرهمی", "اورال", "لباس راحتی", "لباس ورزشی", "لباس ساحلی", "لباس زیر"] },
    { name: "کفش", types: ["کفش پاشنه‌بلند", "پاشنه کوتاه", "استیلتو", "پامپ", "لوفر", "کالج", "باله", "مری‌جین", "اسنیکر", "کتانی", "صندل", "اسلاید", "اسپادریل", "بوت", "نیم‌بوت", "بوت بلند", "چلسی‌بوت", "کفش رسمی", "کفش ورزشی", "دمپایی"] },
    { name: "کیف", types: ["کیف دستی", "کیف دوشی", "کراس‌بادی", "کلاچ", "توت‌بگ", "کیف هوبو", "کیف باکت", "کیف سدل", "کیف کمری", "کیف مینی", "کیف مجلسی", "کیف لپ‌تاپ", "کوله‌پشتی", "کیف مسافرتی", "کیف ساحلی"] },
    { name: "اکسسوری‌های سر و مو", types: ["روسری", "شال", "اسکارف", "کلاه", "هدبند", "تل", "گیره مو", "کلیپس", "پاپیون مو", "کش مو", "اسکرانچی", "سنجاق", "اکسسوری تزئینی مو"] },
    { name: "زیورآلات", types: ["گوشواره", "گردنبند", "زنجیر", "چوکر", "آویز", "دستبند", "النگو", "انگشتر", "پابند", "پیرسینگ", "سنجاق سینه", "بروچ", "زیورآلات بدن"] },
    { name: "ساعت و اکسسوری مچ", types: ["ساعت کلاسیک", "ساعت فشن", "ساعت هوشمند", "دستبند ساعت", "دستبند ترکیبی"] },
    { name: "عینک", types: ["عینک آفتابی", "عینک طبی", "زنجیر عینک", "بند عینک"] },
    { name: "کمربند و اکسسوری لباس", types: ["کمربند چرمی", "کمربند زنجیری", "کمربند پارچه‌ای", "ساسبند", "سنجاق لباس", "گل سینه", "اکسسوری تزئینی لباس"] },
    { name: "جوراب و پوشیدنی‌های ظریف", types: ["جوراب", "جوراب‌شلواری", "استاکینگ", "جوراب بلند", "ساق‌پا", "دستکش", "دستکش چرمی", "دستکش مجلسی"] },
    { name: "اکسسوری‌های گردن و شانه", types: ["شال گردن", "اسکارف", "شنل", "کیپ", "استول"] },
    { name: "اکسسوری‌های کاربردی شخصی", types: ["کیف پول", "جاکارتی", "جاکلیدی", "قاب موبایل", "بند موبایل", "کیف لوازم آرایش", "چتر", "بادبزن"] },
    { name: "اکسسوری‌های لوکس یا استایل‌ساز", types: ["عطر", "ادکلن", "زیورآلات لوکس", "ساعت لوکس", "کیف برند", "دستکش چرمی", "روسری ابریشمی", "اکسسوری فلزی", "اکسسوری مرواریدی"] },
    { name: "آرایش و زیبایی", types: ["رژلب", "آرایش چشم", "کرم و آرایش صورت", "لاک ناخن", "طراحی ناخن", "مژه", "ابرو", "نوع میکاپ"] },
    { name: "مو و آرایش مو", types: ["مدل مو", "رنگ مو", "اکستنشن", "بافت مو", "شینیون", "فر مو", "صافی مو"] },
    { name: "جزئیات تکمیلی استایل", details: ["نوع عطر", "رنگ ناخن", "رنگ رژ", "فرم ابرو", "مدل مو", "رنگ‌بندی لباس", "جنس پارچه", "بافت", "طرح", "چاپ", "لوگو", "نوع ست‌کردن اکسسوری‌ها"] }
  ];

  const node = (tag, className, text) => {
    const element = document.createElement(tag);
    if (className) element.className = className;
    if (text !== undefined) element.textContent = text;
    return element;
  };

  const maximumReferenceBytes = 4 * 1024 * 1024;
  const allowedReferenceTypes = new Set(["image/jpeg", "image/png", "image/webp"]);
  const createReferenceControl = categoryName => {
    const wrapper = node("div", "full-style-reference-control");
    const label = node("label", "full-style-control-label", `عکس الهام برای ${categoryName} (اختیاری)`);
    const input = document.createElement("input");
    input.type = "file";
    input.accept = "image/jpeg,image/png,image/webp,.jpg,.jpeg,.png,.webp";
    input.className = "full-style-reference-input";
    const note = node("p", "full-style-detail-hint", "یک عکس برای همین دسته بفرست؛ حداکثر ۴ مگابایت. مجموع عکس‌های الهام در کل فرم حداکثر ۸ مگابایت است.");
    const preview = node("div", "full-style-reference-preview");
    preview.hidden = true;
    const image = document.createElement("img");
    image.alt = `عکس الهام ${categoryName}`;
    const fileName = node("span");
    const clear = node("button", "secondary-button", "حذف عکس");
    clear.type = "button";
    let objectUrl = null;
    const clearImage = () => {
      if (objectUrl) URL.revokeObjectURL(objectUrl);
      objectUrl = null;
      image.removeAttribute("src");
      fileName.textContent = "";
      preview.hidden = true;
    };
    input.addEventListener("change", () => {
      clearImage();
      const file = input.files?.[0];
      if (!file) {
        note.textContent = "یک عکس برای همین دسته بفرست؛ حداکثر ۴ مگابایت. مجموع عکس‌های الهام در کل فرم حداکثر ۸ مگابایت است.";
        note.classList.remove("is-error");
        window.dispatchEvent(new Event("full-style:changed"));
        return;
      }
      if (!allowedReferenceTypes.has(file.type) || file.size <= 0 || file.size > maximumReferenceBytes) {
        input.value = "";
        note.textContent = "فقط JPG، PNG یا WebP با اندازهٔ حداکثر ۴ مگابایت قابل‌استفاده است.";
        note.classList.add("is-error");
        window.dispatchEvent(new Event("full-style:changed"));
        return;
      }
      note.textContent = "این عکس هنگام نوشتن پرامپت به‌عنوان مرجع همین دسته به مدل فرستاده می‌شود.";
      note.classList.remove("is-error");
      objectUrl = URL.createObjectURL(file);
      image.src = objectUrl;
      fileName.textContent = file.name;
      preview.hidden = false;
      window.dispatchEvent(new Event("full-style:changed"));
    });
    clear.addEventListener("click", () => {
      input.value = "";
      clearImage();
      note.textContent = "یک عکس برای همین دسته بفرست؛ حداکثر ۴ مگابایت. مجموع عکس‌های الهام در کل فرم حداکثر ۸ مگابایت است.";
      note.classList.remove("is-error");
      window.dispatchEvent(new Event("full-style:changed"));
    });
    preview.append(image, fileName, clear);
    wrapper.append(label, input, note, preview);
    return { wrapper, input };
  };

  const groups = [];
  for (const category of categories) {
    const fieldset = node("fieldset", "full-style-group");
    const legend = node("legend");
    const categoryToggle = document.createElement("input");
    categoryToggle.type = "checkbox";
    categoryToggle.className = "full-style-category-toggle";
    const categoryLabel = node("label", "full-style-category-label");
    const title = node("strong", "", category.name);
    categoryLabel.append(categoryToggle, title);
    legend.append(categoryLabel);
    const options = node("div", "full-style-options");
    options.hidden = true;

    const detailInputs = [];
    const referenceControl = createReferenceControl(category.name);
    const updateCategoryValidity = () => {
      if (category.types) return;
      const hasSelection = detailInputs.some(item => item.checkbox.checked);
      categoryToggle.setCustomValidity(enabled.checked && categoryToggle.checked && !hasSelection
        ? "برای این گروه دست‌کم یک جزئیات را انتخاب و توضیح بده."
        : "");
    };

    if (category.types) {
      const typeLabel = node("label", "full-style-control-label", "نوع موردنظر (یک گزینه)");
      const typeSelect = document.createElement("select");
      typeSelect.className = "full-style-type";
      typeSelect.required = true;
      typeSelect.disabled = true;
      const placeholder = document.createElement("option");
      placeholder.value = "";
      placeholder.selected = true;
      placeholder.disabled = true;
      placeholder.textContent = "یک نوع را انتخاب کن";
      typeSelect.append(placeholder);
      typeSelect.addEventListener("change", () => window.dispatchEvent(new Event("full-style:changed")));
      category.types.forEach(type => {
        const option = document.createElement("option");
        option.value = type;
        option.textContent = type;
        typeSelect.append(option);
      });
      const detailsLabel = node("label", "full-style-control-label", "توضیح دربارهٔ این مورد");
      const details = document.createElement("textarea");
      details.className = "full-style-details";
      details.rows = 2;
      details.maxLength = 500;
      details.required = true;
      details.disabled = true;
      details.placeholder = "رنگ، جنس، فرم، جزئیات یا نکتهٔ دلخواه را بنویس…";
      details.addEventListener("input", () => window.dispatchEvent(new Event("full-style:changed")));
      options.append(typeLabel, typeSelect, detailsLabel, details, referenceControl.wrapper);
      groups.push({ category, fieldset, categoryToggle, options, typeSelect, details, referenceInput: referenceControl.input });
    } else {
      const hint = node("p", "full-style-detail-hint", "هر جزئیاتی را که می‌خواهی جداگانه تیک بزن و مقدارش را توضیح بده.");
      const detailsList = node("div", "full-style-detail-list");
      category.details.forEach(detail => {
        const row = node("div", "full-style-detail-row");
        const label = node("label", "full-style-detail-choice");
        const checkbox = document.createElement("input");
        checkbox.type = "checkbox";
        checkbox.disabled = true;
        const detailName = node("strong", "", detail);
        label.append(checkbox, detailName);
        const input = document.createElement("input");
        input.type = "text";
        input.maxLength = 200;
        input.disabled = true;
        input.required = true;
        input.placeholder = `توضیح ${detail}`;
        checkbox.addEventListener("change", () => {
          input.disabled = !enabled.checked || !categoryToggle.checked || !checkbox.checked;
          updateCategoryValidity();
          window.dispatchEvent(new Event("full-style:changed"));
        });
        input.addEventListener("input", () => window.dispatchEvent(new Event("full-style:changed")));
        row.append(label, input);
        detailsList.append(row);
        detailInputs.push({ checkbox, input, detail });
      });
      options.append(hint, detailsList, referenceControl.wrapper);
      groups.push({ category, fieldset, categoryToggle, options, detailInputs, referenceInput: referenceControl.input, updateCategoryValidity });
    }

    const applyGroupState = () => {
      const active = enabled.checked && categoryToggle.checked;
      options.hidden = !active;
      categoryToggle.disabled = !enabled.checked;
      if (groups.find(group => group.category === category)?.typeSelect) {
        const group = groups.find(item => item.category === category);
        group.typeSelect.disabled = !active;
        group.details.disabled = !active;
        group.referenceInput.disabled = !active;
      } else {
        const group = groups.find(item => item.category === category);
        group.detailInputs.forEach(item => {
          item.checkbox.disabled = !active;
          item.input.disabled = !active || !item.checkbox.checked;
        });
        group.referenceInput.disabled = !active;
      }
    };
    categoryToggle.addEventListener("change", () => {
      applyGroupState();
      updateCategoryValidity();
    });
    categoryToggle.addEventListener("change", () => window.dispatchEvent(new Event("full-style:changed")));
    fieldset.append(legend, options);
    list.append(fieldset);
    groups.at(-1).applyState = applyGroupState;
  }

  const sceneReferences = [
    { key: "location", description: document.querySelector("#full-style-location-description"), input: document.querySelector("#full-style-location-image"), note: document.querySelector("#full-style-location-note"), preview: document.querySelector("#full-style-location-preview"), image: document.querySelector("#full-style-location-preview-image"), fileName: document.querySelector("#full-style-location-file-name"), clear: document.querySelector("#full-style-location-clear") },
    { key: "humanModel", description: document.querySelector("#full-style-human-model-description"), input: document.querySelector("#full-style-human-model-image"), note: document.querySelector("#full-style-human-model-note"), preview: document.querySelector("#full-style-human-model-preview"), image: document.querySelector("#full-style-human-model-preview-image"), fileName: document.querySelector("#full-style-human-model-file-name"), clear: document.querySelector("#full-style-human-model-clear") }
  ];
  const clearScenePreview = reference => {
    if (reference.objectUrl) URL.revokeObjectURL(reference.objectUrl);
    reference.objectUrl = null;
    reference.image.removeAttribute("src");
    reference.fileName.textContent = "";
    reference.preview.hidden = true;
  };
  for (const reference of sceneReferences) {
    reference.initialNote = reference.note.dataset.initialNote || reference.note.textContent;
    reference.input.addEventListener("change", () => {
      clearScenePreview(reference);
      reference.note.classList.remove("is-error");
      const file = reference.input.files?.[0];
      if (!file) {
        reference.note.textContent = reference.initialNote;
        window.dispatchEvent(new Event("full-style:changed"));
        return;
      }
      if (!allowedReferenceTypes.has(file.type) || file.size <= 0 || file.size > maximumReferenceBytes) {
        reference.input.value = "";
        reference.note.textContent = reference.note.dataset.invalidNote || reference.initialNote;
        reference.note.classList.add("is-error");
        window.dispatchEvent(new Event("full-style:changed"));
        return;
      }
      reference.note.textContent = reference.note.dataset.selectedNote || reference.initialNote;
      reference.objectUrl = URL.createObjectURL(file);
      reference.image.src = reference.objectUrl;
      reference.fileName.textContent = file.name;
      reference.preview.hidden = false;
      window.dispatchEvent(new Event("full-style:changed"));
    });
    reference.description.addEventListener("input", () => window.dispatchEvent(new Event("full-style:changed")));
    reference.clear.addEventListener("click", () => {
      reference.input.value = "";
      clearScenePreview(reference);
      reference.note.textContent = reference.initialNote;
      reference.note.classList.remove("is-error");
      window.dispatchEvent(new Event("full-style:changed"));
    });
    reference.applyState = () => {
      reference.description.disabled = !enabled.checked;
      reference.input.disabled = !enabled.checked;
      reference.clear.disabled = !enabled.checked || !reference.input.files?.length;
    };
    reference.applyState();
  }

  enabled.addEventListener("change", () => {
    editor.hidden = !enabled.checked;
    groups.forEach(group => {
      group.applyState();
      group.updateCategoryValidity?.();
    });
    sceneReferences.forEach(reference => reference.applyState());
    window.dispatchEvent(new Event("full-style:changed"));
  });

  window.fullStyleWizard = {
    getSelections() {
      if (!enabled.checked) return [];
      const selections = [];
      for (const group of groups) {
        if (!group.categoryToggle.checked) continue;
        if (group.typeSelect) {
          if (group.typeSelect.value) {
            selections.push({ category: group.category.name, type: group.typeSelect.value, details: group.details.value.trim() });
          }
        } else {
          group.detailInputs.filter(item => item.checkbox.checked).forEach(item => {
            selections.push({ category: group.category.name, type: item.detail, details: item.input.value.trim() });
          });
        }
      }
      return selections;
    },
    getReferenceImages() {
      if (!enabled.checked) return [];
      return groups.flatMap(group => {
        const file = group.categoryToggle.checked ? group.referenceInput.files?.[0] : null;
        return file ? [{ category: group.category.name, file }] : [];
      });
    },
    getSceneReferences() {
      if (!enabled.checked) return {};
      return Object.fromEntries(sceneReferences.flatMap(reference => {
        const description = reference.description.value.trim();
        const file = reference.input.files?.[0] || null;
        return description || file ? [[reference.key, { description, file }]] : [];
      }));
    }
  };
})();
