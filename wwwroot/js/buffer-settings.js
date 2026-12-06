(() => {
  const test = document.getElementById('buffer-test');
  const refresh = document.getElementById('buffer-refresh-channels');
  const org = document.getElementById('buffer-organization');
  const channel = document.getElementById('buffer-channel');
  const save = document.getElementById('buffer-save-selection');
  const status = document.getElementById('buffer-status');
  const connection = document.getElementById('buffer-connection');
  if (!test || !org || !channel || !status) return;

  const show = (message, error = false) => { status.textContent = message; status.classList.toggle('field-error', error); };
  async function loadChannels() {
    if (!org.value) return show('ابتدا سازمان Buffer را انتخاب کنید.', true);
    show('در حال دریافت کانال‌ها…');
    try {
      const response = await fetch(`/api/buffer/channels?organizationId=${encodeURIComponent(org.value)}`);
      const result = await response.json();
      if (!response.ok) throw new Error(result.error || 'دریافت کانال‌ها ناموفق بود.');
      const previous = channel.value || connection?.dataset.channelId;
      channel.replaceChildren(new Option('یک کانال Instagram انتخاب کنید', ''));
      for (const item of result.channels) {
        const option = new Option(`${item.name}${item.disconnected ? ' (قطع‌شده)' : ''}${item.locked ? ' (قفل‌شده)' : ''}`, item.id);
        option.dataset.name = item.name;
        option.disabled = item.disconnected || item.locked;
        channel.add(option);
      }
      if (previous) channel.value = previous;
      show(result.channels.length ? `${result.channels.length} کانال Instagram دریافت شد.` : 'کانال Instagram در این سازمان پیدا نشد.', !result.channels.length);
    } catch (error) { show(error.message, true); }
  }
  async function loadOrganizations() {
    show('در حال دریافت سازمان‌های Buffer…');
    try {
      const response = await fetch('/api/buffer/test');
      const result = await response.json();
      if (!response.ok) throw new Error(result.error || 'اتصال برقرار نشد.');
      const previous = org.value || connection?.dataset.organizationId;
      org.replaceChildren(new Option('سازمان را انتخاب کنید', ''));
      for (const item of result.organizations) org.add(new Option(item.name, item.id));
      if (previous) org.value = previous;
      show(result.message || 'اتصال Buffer برقرار است.');
      if (org.value) await loadChannels();
    } catch (error) { show(error.message, true); }
  }
  test.addEventListener('click', loadOrganizations);
  org.addEventListener('change', loadChannels);
  refresh?.addEventListener('click', loadChannels);
  save?.addEventListener('click', async () => {
    if (!org.value || !channel.value) return show('سازمان و کانال Instagram را انتخاب کنید.', true);
    show('در حال ذخیره مقصد…');
    try {
      const response = await fetch('/api/buffer/selection', {
        method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ organizationId: org.value, channelId: channel.value })
      });
      const result = await response.json();
      if (!response.ok) throw new Error(result.error || 'ذخیره مقصد ناموفق بود.');
      show('سازمان و کانال برای حساب شما ذخیره شد.');
      if (connection) {
        connection.dataset.organizationId = org.value;
        connection.dataset.channelId = channel.value;
        connection.dataset.channelName = channel.selectedOptions[0]?.dataset.name || '';
      }
    } catch (error) { show(error.message, true); }
  });
  if (connection) loadOrganizations();
})();
