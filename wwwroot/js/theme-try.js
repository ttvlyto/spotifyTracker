// Live preview for /themes/try. Uses document-level event delegation so it keeps working after Blazor's
// enhanced navigation swaps pages in. Only strict #rrggbb values are ever applied. Nothing is stored.
(() => {
  const hex = /^#[0-9a-fA-F]{6}$/;
  const cssName = token => '--' + token.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase();

  function refresh(form) {
    const preview = document.getElementById('theme-preview');
    const output = document.getElementById('theme-json');
    if (!preview || !output) return;

    const colors = {};
    for (const input of form.querySelectorAll('input[type=color][data-token]')) {
      if (!hex.test(input.value)) continue;
      preview.style.setProperty(cssName(input.dataset.token), input.value);
      colors[input.dataset.token] = input.value.toLowerCase();
    }

    const dark = form.elements.namedItem('dark').value === 'true';
    preview.style.setProperty('color-scheme', dark ? 'dark' : 'light');

    const name = (form.elements.namedItem('name').value.trim() || 'My theme').slice(0, 40);
    const id = name.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 40) || 'my-theme';
    output.value = JSON.stringify({ Id: id, Name: name, Dark: dark, Colors: colors }, null, 2);
  }

  document.addEventListener('input', event => {
    const form = event.target.closest && event.target.closest('#theme-try');
    if (!form) return;

    const hexFor = event.target.dataset.hexFor;
    if (hexFor) {
      if (!hex.test(event.target.value)) return;
      const picker = form.querySelector(`input[type=color][data-token="${hexFor}"]`);
      if (picker) picker.value = event.target.value;
    } else if (event.target.type === 'color') {
      const text = form.querySelector(`input[data-hex-for="${event.target.dataset.token}"]`);
      if (text) text.value = event.target.value;
    }
    refresh(form);
  });

  document.addEventListener('change', event => {
    const form = event.target.closest && event.target.closest('#theme-try');
    if (form) refresh(form);
  });

  document.addEventListener('click', event => {
    if (event.target.id !== 'theme-copy') return;
    const output = document.getElementById('theme-json');
    if (output && navigator.clipboard) navigator.clipboard.writeText(output.value);
  });
})();
