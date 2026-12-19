// Shared: modal Add/Edit + inline details + code uppercase + arabic-digit conversion + save loading
(function () {
  'use strict';

  function arabicToEnglish(s) {
    if (!s) return s;
    var ar = '٠١٢٣٤٥٦٧٨٩', fa = '۰۱۲۳۴۵۶۷۸۹';
    return s.replace(/[٠-٩۰-۹]/g, function (ch) {
      var i = ar.indexOf(ch); if (i >= 0) return String(i);
      var j = fa.indexOf(ch); if (j >= 0) return String(j);
      return ch;
    });
  }

  function setFormValue(form, key, val) {
    var els = form.querySelectorAll('[name="' + key + '"]');
    if (!els.length) {
      var alt = key.charAt(0).toUpperCase() + key.slice(1);
      els = form.querySelectorAll('[name="' + alt + '"]');
    }
    els.forEach(function (el) {
      if (el.type === 'checkbox') {
        if (Array.isArray(val)) {
            el.checked = val.map(String).indexOf(el.value) >= 0;
        } else {
            el.checked = !!val;
        }
      } else if (el.tagName === 'SELECT' && el.multiple) {
        var arr = Array.isArray(val) ? val.map(String) : [];
        Array.from(el.options).forEach(function (op) { op.selected = arr.indexOf(op.value) >= 0; });
      } else {
        if (el.value != val) {
          el.value = (val === null || val === undefined) ? '' : val;
          el.dispatchEvent(new Event('change', { bubbles: true }));
        }
      }
    });
  }

  function resetForm(form, isAdd, defaults) {
    form.classList.remove('was-validated');
    form.reset();
    var idEl = form.querySelector('[name="Id"]'); if (idEl) idEl.value = '';
    if (isAdd && defaults) Object.keys(defaults).forEach(function (k) { setFormValue(form, k, defaults[k]); });
    var saveBtn = form.querySelector('.btn-save');
    if (saveBtn) {
      saveBtn.disabled = false;
      var t = saveBtn.querySelector('.btn-text'); if (t) t.classList.remove('d-none');
      var l = saveBtn.querySelector('.btn-loading'); if (l) l.classList.add('d-none');
    }
    var modalEl = form.closest('.modal');
    if (modalEl) {
      var lblAdd = modalEl.querySelector('.lbl-add');
      var lblEdit = modalEl.querySelector('.lbl-edit');
      if (lblAdd) lblAdd.classList.toggle('d-none', !isAdd);
      if (lblEdit) lblEdit.classList.toggle('d-none', isAdd);
    }
  }

  // Add buttons
  document.querySelectorAll('.btn-add-entity').forEach(function (btn) {
    btn.addEventListener('click', function () {
      var formId = btn.getAttribute('data-form'); if (!formId) return;
      var form = document.getElementById(formId); if (!form) return;
      var defaults = {};
      try { var d = btn.getAttribute('data-defaults'); if (d) defaults = JSON.parse(d); } catch (e) {}
      // Defaults for common fields
      if (form.querySelector('[name="IsActive"][type="checkbox"]') && !('IsActive' in defaults)) defaults.IsActive = true;
      resetForm(form, true, defaults);
    });
  });

  // Edit buttons
  document.querySelectorAll('.btn-edit-entity').forEach(function (btn) {
    btn.addEventListener('click', function () {
      var formId = btn.getAttribute('data-form'); var form = document.getElementById(formId); if (!form) return;
      var url = btn.getAttribute('data-get-url'); var modalSel = btn.getAttribute('data-modal');
      resetForm(form, false, null);
      fetch(url, { credentials: 'same-origin' })
        .then(function (r) { if (!r.ok) throw new Error(); return r.json(); })
        .then(function (d) {
          Object.keys(d).forEach(function (k) { setFormValue(form, k, d[k]); });
          if (modalSel) bootstrap.Modal.getOrCreateInstance(document.querySelector(modalSel)).show();
          form.dispatchEvent(new CustomEvent('edit-loaded', { detail: d }));
        })
        .catch(function () { alert(window.T('Failed to load record.')); });
    });
  });

  // Live uppercase + no spaces
  document.querySelectorAll('input[data-uppercase-no-space]').forEach(function (inp) {
    inp.addEventListener('input', function () {
      var allowDash = inp.hasAttribute('data-allow-dash');
      var rx = allowDash ? /[^A-Z0-9\-]/g : /[^A-Z0-9]/g;
      var v = (inp.value || '').toUpperCase().replace(/\s+/g, '').replace(rx, '');
      if (v !== inp.value) inp.value = v;
    });
  });

  // Arabic digits → English on input/blur
  document.querySelectorAll('input[data-arabic-digits]').forEach(function (inp) {
    inp.addEventListener('input', function () {
      var v = arabicToEnglish(inp.value || '');
      if (v !== inp.value) inp.value = v;
    });
  });

  // Form submit: validate + show loading
  document.querySelectorAll('form.entity-form').forEach(function (form) {
    form.addEventListener('submit', function (e) {
      // Convert Arabic digits in any number-like input
      form.querySelectorAll('input[data-arabic-digits], input[type="number"]').forEach(function (inp) {
        inp.value = arabicToEnglish(inp.value || '');
      });
      if (!form.checkValidity()) {
        e.preventDefault(); e.stopPropagation();
        form.classList.add('was-validated');
        return;
      }
      var saveBtn = form.querySelector('.btn-save');
      if (saveBtn) {
        saveBtn.disabled = true;
        var t = saveBtn.querySelector('.btn-text'); if (t) t.classList.add('d-none');
        var l = saveBtn.querySelector('.btn-loading'); if (l) l.classList.remove('d-none');
      }
    });
  });

  // Inline details toggle is handled globally by inline-details.js (loaded in _Layout).
  // Do NOT attach a duplicate handler here — it caused the row to open then immediately close.

  // Tooltips
  document.querySelectorAll('[data-bs-toggle="tooltip"]').forEach(function (el) {
    try { new bootstrap.Tooltip(el); } catch (e) {}
  });
})();
