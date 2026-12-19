(function () {
  'use strict';

  var modalEl = document.getElementById('collegeModal');
  if (!modalEl) return;
  var modal = bootstrap.Modal.getOrCreateInstance(modalEl);
  var form = document.getElementById('collegeForm');
  var titleEl = document.getElementById('collegeModalTitle');
  var subEl = document.getElementById('collegeModalSubtitle');
  var saveLabel = document.getElementById('save-label');
  var btnSave = document.getElementById('btnSaveCollege');
  var fId = document.getElementById('college-id');
  var fCode = document.getElementById('f-code');
  var fEn = document.getElementById('f-name-en');
  var fAr = document.getElementById('f-name-ar');
  var fDesc = document.getElementById('f-desc');
  var fActive = document.getElementById('f-active');
  var counter = document.getElementById('desc-counter');

  function resetForm(forAdd) {
    form.classList.remove('was-validated');
    fId.value = ''; fCode.value = ''; fEn.value = ''; fAr.value = ''; fDesc.value = '';
    fActive.checked = true;
    counter.textContent = '0';
    titleEl.innerHTML = forAdd
      ? '<i class="bi bi-building"></i> ' + window.T('Add College')
      : '<i class="bi bi-pencil-square"></i> ' + window.T('Edit College');
    subEl.textContent = forAdd
      ? window.T('Create a new college and prepare it for academic scheduling.')
      : window.T('Update the college details.');
    saveLabel.textContent = forAdd ? window.T('Save College') : window.T('Update College');
  }

  // Add button
  var btnAdd = document.getElementById('btnAddCollege');
  if (btnAdd) btnAdd.addEventListener('click', function () { resetForm(true); });

  // Edit buttons — load via AJAX
  document.querySelectorAll('.btn-edit-college').forEach(function (btn) {
    btn.addEventListener('click', function () {
      var id = btn.getAttribute('data-id');
      resetForm(false);
      fetch('/Colleges/Get/' + id, { credentials: 'same-origin' })
        .then(function (r) { if (!r.ok) throw new Error('Failed to load college.'); return r.json(); })
        .then(function (d) {
          fId.value = d.id || '';
          fCode.value = d.code || '';
          fEn.value = d.nameEn || '';
          fAr.value = d.nameAr || '';
          fDesc.value = d.description || '';
          fActive.checked = !!d.isActive;
          counter.textContent = (fDesc.value || '').length;
          modal.show();
        })
        .catch(function () { alert(window.T('Failed to load college.')); });
    });
  });

  // Code: uppercase + strip spaces live
  if (fCode) {
    fCode.addEventListener('input', function () {
      var v = (fCode.value || '').toUpperCase().replace(/\s+/g, '').replace(/[^A-Z0-9]/g, '');
      if (v !== fCode.value) fCode.value = v;
    });
  }

  // Description counter
  if (fDesc && counter) {
    fDesc.addEventListener('input', function () { counter.textContent = (fDesc.value || '').length; });
  }

  // Submit: validate + show loading state
  if (form) {
    form.addEventListener('submit', function (e) {
      if (!form.checkValidity()) {
        e.preventDefault(); e.stopPropagation();
        form.classList.add('was-validated');
        return;
      }
      btnSave.disabled = true;
      btnSave.querySelector('.btn-text').classList.add('d-none');
      btnSave.querySelector('.btn-loading').classList.remove('d-none');
    });
  }

  // Bootstrap tooltips
  var tt = document.querySelectorAll('[data-bs-toggle="tooltip"]');
  tt.forEach(function (el) { try { new bootstrap.Tooltip(el); } catch (e) {} });
})();
