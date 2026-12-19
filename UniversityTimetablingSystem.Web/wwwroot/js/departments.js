(function () {
  'use strict';
  var modalEl = document.getElementById('deptModal');
  if (!modalEl) return;
  var modal = bootstrap.Modal.getOrCreateInstance(modalEl);
  var form = document.getElementById('deptForm');
  var titleEl = document.getElementById('deptModalTitle');
  var subEl = document.getElementById('deptModalSubtitle');
  var saveLabel = document.getElementById('dept-save-label');
  var btnSave = document.getElementById('btnSaveDept');
  var fId = document.getElementById('dept-id');
  var fCode = document.getElementById('d-code');
  var fEn = document.getElementById('d-name-en');
  var fAr = document.getElementById('d-name-ar');
  var fActive = document.getElementById('d-active');
  var fCollege = document.getElementById('d-college');

  function resetForm(forAdd) {
    form.classList.remove('was-validated');
    fId.value = ''; fCode.value = ''; fEn.value = ''; fAr.value = '';
    fActive.checked = true; fCollege.value = '';
    titleEl.innerHTML = forAdd
      ? '<i class="bi bi-diagram-3"></i> ' + window.T('Add Department')
      : '<i class="bi bi-pencil-square"></i> ' + window.T('Edit Department');
    subEl.textContent = forAdd
      ? window.T('Create a department and link it to its college for scheduling readiness.')
      : window.T('Update the department details.');
    saveLabel.textContent = forAdd ? window.T('Save Department') : window.T('Update Department');
    btnSave.disabled = false;
    btnSave.querySelector('.btn-text').classList.remove('d-none');
    btnSave.querySelector('.btn-loading').classList.add('d-none');
  }

  var btnAdd = document.getElementById('btnAddDept');
  if (btnAdd) btnAdd.addEventListener('click', function () {
    resetForm(true);
    var dc = btnAdd.getAttribute('data-default-college');
    if (dc && dc !== '0') fCollege.value = dc;
  });

  document.querySelectorAll('.btn-edit-dept').forEach(function (btn) {
    btn.addEventListener('click', function () {
      var id = btn.getAttribute('data-id');
      resetForm(false);
      fetch('/Departments/Get/' + id, { credentials: 'same-origin' })
        .then(function (r) { if (!r.ok) throw new Error(); return r.json(); })
        .then(function (d) {
          fId.value = d.id || '';
          fCode.value = d.code || '';
          fEn.value = d.nameEn || '';
          fAr.value = d.nameAr || '';
          fCollege.value = d.collegeId || '';
          fActive.checked = !!d.isActive;
          modal.show();
        })
        .catch(function () { alert(window.T('Failed to load record.')); });
    });
  });

  if (fCode) {
    fCode.addEventListener('input', function () {
      var v = (fCode.value || '').toUpperCase().replace(/\s+/g, '').replace(/[^A-Z0-9]/g, '');
      if (v !== fCode.value) fCode.value = v;
    });
  }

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

  document.querySelectorAll('[data-bs-toggle="tooltip"]').forEach(function (el) {
    try { new bootstrap.Tooltip(el); } catch (e) {}
  });
})();
