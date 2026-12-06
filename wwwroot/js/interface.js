(() => {
  const button = document.querySelector('#theme-toggle');
  if (!button) return;
  const update = () => {
    const dark = document.documentElement.dataset.theme === 'dark';
    button.setAttribute('aria-pressed', String(dark));
    button.setAttribute('aria-label', dark ? 'فعال کردن حالت روشن' : 'فعال کردن حالت تاریک');
    button.innerHTML = dark ? '☀ <span>حالت روشن</span>' : '☾ <span>حالت تاریک</span>';
  };
  button.addEventListener('click', () => {
    const theme = document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark';
    document.documentElement.dataset.theme = theme;
    try { localStorage.setItem('studio-theme', theme); } catch { /* The theme still works for this page. */ }
    update();
  });
  update();
})();
