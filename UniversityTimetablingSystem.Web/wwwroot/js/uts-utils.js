// UTS shared client utilities — keep simple, no frameworks.

// Shared HTML escaping helper to prevent XSS in innerHTML templates
function utsEscapeHtml(str) {
  if (str == null) return '';
  return String(str)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}
window.utsEscapeHtml = utsEscapeHtml;

// Arabic / Persian digits → ASCII digits
function utsNormalizeDigits(str) {
  if (str == null) return str;
  return String(str)
    .replace(/[\u0660-\u0669]/g, d => String.fromCharCode(d.charCodeAt(0) - 0x0660 + 48))
    .replace(/[\u06F0-\u06F9]/g, d => String.fromCharCode(d.charCodeAt(0) - 0x06F0 + 48));
}

// Auto-normalize Arabic digits in inputs marked [data-arabic-digits]
document.addEventListener('input', function (e) {
  const t = e.target;
  if (!(t instanceof HTMLInputElement)) return;
  if (t.matches('[data-arabic-digits]') || t.type === 'number') {
    const before = t.value;
    const after = utsNormalizeDigits(before);
    if (before !== after) t.value = after;
  }
  if (t.matches('[data-uppercase]')) {
    const pos = t.selectionStart;
    t.value = t.value.toUpperCase();
    if (pos !== null) t.setSelectionRange(pos, pos);
  }
});

// Delegated confirm handler for forms with data-confirm="..." (safe against apostrophes/XSS)
document.addEventListener('submit', function (e) {
  const f = e.target;
  if (!(f instanceof HTMLFormElement)) return;
  const msg = f.dataset.confirm;
  if (msg && !window.confirm(msg)) {
    e.preventDefault();
  }
}, true);

// Disable submit button while form posting (only if submission was not prevented by validation)
document.addEventListener('submit', function (e) {
  const f = e.target;
  if (!(f instanceof HTMLFormElement)) return;
  const btn = f.querySelector('button[type="submit"], input[type="submit"]');
  if (btn && !btn.dataset.noDisable) {
    setTimeout(() => {
      if (e.defaultPrevented) return;
      btn.disabled = true;
      if (btn.tagName === 'BUTTON') {
        btn.dataset.original = btn.innerHTML;
        btn.innerHTML = '<span class="spinner-border spinner-border-sm"></span>';
      }
    }, 0);
  }
});

// Topbar live clock is handled by _Layout.cshtml (locale-aware).
