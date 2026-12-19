// Reusable inline details panel: AJAX-load partial into a row beneath the clicked row.
// Markup contract per row:
//   <tr class="row-main" data-id="X">
//     ... <button class="toggle-btn" data-id="X" data-url="/Controller/DetailsPanel/X"><i class="bi bi-eye"></i></button>
//   </tr>
//   <tr class="row-detail d-none" data-id="X"><td colspan="..."><div class="detail-target"></div></td></tr>
// Also accepts ".js-details-toggle" with data-details-url + data-row-id (alias for cross-cutting use).

(function () {
  'use strict';

  function findTrigger(target) {
    return target.closest('.toggle-btn, .js-details-toggle');
  }

  function getId(btn) {
    return btn.dataset.id || btn.dataset.rowId || '';
  }
  function getUrl(btn) {
    return btn.dataset.url || btn.dataset.detailsUrl || '';
  }

  function resetIcon(i) {
    if (!i) return;
    if (i.classList.contains('bi-x-lg')) i.className = 'bi bi-eye';
    if (i.classList.contains('bi-chevron-up')) i.className = 'bi bi-chevron-down';
  }
  function setOpenIcon(i) {
    if (!i) return;
    if (i.classList.contains('bi-eye')) i.className = 'bi bi-x-lg';
    else if (i.classList.contains('bi-chevron-down')) i.className = 'bi bi-chevron-up';
  }

  document.addEventListener('click', async function (ev) {
    const btn = findTrigger(ev.target);
    if (!btn) return;
    ev.preventDefault();
    const id = getId(btn);
    const url = getUrl(btn);
    if (!id || !url) return;

    const detailRow = document.querySelector('.row-detail[data-id="' + id + '"]');
    if (!detailRow) {
      console.warn('[inline-details] No <tr class="row-detail" data-id="' + id + '"> found in this page.');
      return;
    }
    const target = detailRow.querySelector('.detail-target');
    const isOpen = !detailRow.classList.contains('d-none');

    // Close all other detail rows + reset their icons
    document.querySelectorAll('.row-detail').forEach(function (r) { r.classList.add('d-none'); });
    document.querySelectorAll('.toggle-btn i, .js-details-toggle i').forEach(resetIcon);
    if (isOpen) return; // toggling off

    target.innerHTML = '<div class="text-muted small p-3"><span class="spinner-border spinner-border-sm me-2"></span> ' + window.T('Loading details...') + '</div>';
    detailRow.classList.remove('d-none');
    setOpenIcon(btn.querySelector('i'));

    try {
      const res = await fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
      if (!res.ok) throw new Error('HTTP ' + res.status);
      target.innerHTML = await res.text();
    } catch (err) {
      console.error('[inline-details] load failed:', err);
      target.innerHTML = '<div class="alert alert-danger m-2 mb-0"><i class="bi bi-exclamation-triangle"></i> ' + window.T('Unable to load details. Please try again.') + '</div>';
    }
  });

  // Generic table search/filter helper.
  function utsApplyFilters(tableSelector) {
    const table = document.querySelector(tableSelector);
    if (!table) return;
    const filters = {};
    document.querySelectorAll('[data-filter-target="' + tableSelector + '"]').forEach(function (inp) {
      filters[inp.dataset.filterField] = (inp.value || '').toLowerCase();
    });
    table.querySelectorAll('tr.row-main').forEach(function (row) {
      let show = true;
      for (const k in filters) {
        const v = filters[k];
        if (!v) continue;
        const rowVal = (row.dataset[k] || '').toLowerCase();
        if (k === 'search') { if (!rowVal.includes(v)) show = false; }
        else { if (rowVal !== v) show = false; }
      }
      row.style.display = show ? '' : 'none';
      const det = table.querySelector('tr.row-detail[data-id="' + row.dataset.id + '"]');
      if (det && !show) det.classList.add('d-none');
    });
  }
  window.utsApplyFilters = utsApplyFilters;

  document.addEventListener('input', function (e) {
    if (!(e.target instanceof HTMLElement)) return;
    if (e.target.dataset.filterTarget) utsApplyFilters(e.target.dataset.filterTarget);
  });
  document.addEventListener('change', function (e) {
    if (!(e.target instanceof HTMLElement)) return;
    if (e.target.dataset.filterTarget) utsApplyFilters(e.target.dataset.filterTarget);
  });

  // Cascading select helper.
  document.addEventListener('change', async function (e) {
    if (!(e.target instanceof HTMLSelectElement)) return;
    const source = e.target;
    document.querySelectorAll('select[data-cascade-source="#' + source.id + '"]').forEach(async function (target) {
      const url = target.dataset.cascadeUrl.replace('{value}', encodeURIComponent(source.value || ''));
      target.innerHTML = '<option value="">' + window.T('Loading...') + '</option>';
      target.disabled = true;
      try {
        const res = await fetch(url);
        const data = await res.json();
        const valKey = target.dataset.cascadeValue || 'id';
        const txtKey = target.dataset.cascadeText || 'nameEn';
        const placeholder = target.dataset.cascadePlaceholder || window.T('-- Select --');
        target.innerHTML = '';
        const phOpt = document.createElement('option');
        phOpt.value = '';
        phOpt.textContent = placeholder;
        target.appendChild(phOpt);
        data.forEach(function (d) {
          const opt = document.createElement('option');
          opt.value = d[valKey] ?? '';
          opt.textContent = d[txtKey] ?? '';
          target.appendChild(opt);
        });
      } catch (err) {
        target.innerHTML = '<option value="">' + window.T('Failed to load') + '</option>';
      } finally {
        target.disabled = false;
      }
    });
  });

  // Toggle .building-head / .floor-head collapsible blocks
  document.addEventListener('click', function (e) {
    const h = e.target.closest('.building-head, .floor-head');
    if (!h) return;
    const next = h.nextElementSibling;
    if (!next) return;
    h.classList.toggle('collapsed');
    next.style.display = h.classList.contains('collapsed') ? 'none' : '';
  });
})();
