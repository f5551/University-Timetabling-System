(function () {
  'use strict';

  var form = document.getElementById('courseForm');
  if (!form) return;

  // Wizard state variables
  var currentStep = 1;
  var totalSteps = 5;

  // Cache elements
  var modalEl = document.getElementById('courseModal');
  var btnPrev = document.getElementById('btnPrevStep');
  var btnNext = document.getElementById('btnNextStep');
  var btnSave = form.querySelector('.btn-save');

  var colContainer = document.getElementById('colleges-container');
  var colError = document.getElementById('colleges-error');
  var depContainer = document.getElementById('departments-container');
  var depError = document.getElementById('departments-error');
  var semContainer = document.getElementById('semesters-container');
  var semError = document.getElementById('semesters-error');
  var fStudyYear = document.getElementById('f-study-year');
  var progContainer = document.getElementById('programs-container');
  var progError = document.getElementById('programs-error');
  var planItemsTableBody = document.querySelector('#planItemsTable tbody');
  var btnAddPlanItem = document.getElementById('btnAddPlanItem');
  var planItemTemplate = document.getElementById('planItemTemplate');
  var planItemsError = document.getElementById('planItems-error');
  var planItemsHiddenInputs = document.getElementById('planItemsHiddenInputs');
  var perProgramLoadCards = document.getElementById('per-program-load-cards');
  var loadCardTemplate = document.getElementById('loadCardTemplate');
  var loadCardsEmpty = document.getElementById('load-cards-empty');
  var btnApplyLoadToAll = document.getElementById('btnApplyLoadToAll');

  var fCode = document.getElementById('f-code');
  var fNameEn = document.getElementById('f-name-en');
  var fNameAr = document.getElementById('f-name-ar');
  var fActive = document.getElementById('f-active');

  var fLecture = document.getElementById('f-lecture');
  var fTutorial = document.getElementById('f-tutorial');
  var fPractical = document.getElementById('f-practical');
  var fTheoryRoom = document.getElementById('f-theory-room-type');
  var fPracticalRoom = document.getElementById('f-practical-room-type');
  var cReqProj = document.getElementById('cReqProj');
  var cReqComp = document.getElementById('cReqComp');

  var lblTheoryHours = document.getElementById('lbl-theory-hours');
  var lblTheorySessions = document.getElementById('lbl-theory-sessions');
  var lblPracticalHours = document.getElementById('lbl-practical-hours');
  var lblPracticalSessions = document.getElementById('lbl-practical-sessions');
  var lblTotalSessions = document.getElementById('lbl-total-sessions');
  var previewErrorBox = document.getElementById('preview-error-box');

  var theoryInstContainer = document.getElementById('theory-instructors-container');
  var practicalInstContainer = document.getElementById('practical-instructors-container');
  var searchInstructors = document.querySelectorAll('.search-instructors');
  var groupsWrapper = document.getElementById('groups-wrapper');
  var groupsEmpty = document.getElementById('groups-empty');
  var groupsLoading = document.getElementById('groups-loading');
  var groupsContainer = document.getElementById('groups-container');
  var searchGroups = document.getElementById('searchGroups');
  var btnSelectAllGroups = document.getElementById('btnSelectAllGroups');
  var btnClearGroups = document.getElementById('btnClearGroups');
  var groupsError = document.getElementById('groups-error');

  var currentSelectedGroupIds = [];

  // ==========================================
  // WIZARD ENGINE
  // ==========================================
  function showStep(step) {
    currentStep = step;
    
    // Update tabs active state
    for (var s = 1; s <= totalSteps; s++) {
      var tabBtn = document.getElementById('btnStep' + s);
      var tabPane = document.getElementById('step' + s);
      if (s === step) {
        tabBtn.classList.add('active');
        tabPane.classList.add('show', 'active');
      } else {
        tabBtn.classList.remove('active');
        tabPane.classList.remove('show', 'active');
      }
    }

    // Toggle navigation buttons
    if (step === 1) {
      btnPrev.style.display = 'none';
      btnNext.style.display = 'block';
      btnSave.style.display = 'none';
    } else if (step === totalSteps) {
      btnPrev.style.display = 'block';
      btnNext.style.display = 'none';
      btnSave.style.display = 'block';
      buildSummary();
    } else {
      btnPrev.style.display = 'block';
      btnNext.style.display = 'block';
      btnSave.style.display = 'none';
    }
  }

  function validateStep(step) {
    var isValid = true;
    clearValidation();

    if (step === 1) {
      var checkedCol = colContainer.querySelectorAll('.chk-college:checked');
      if (checkedCol.length === 0) { colError.style.setProperty('display', 'block', 'important'); isValid = false; }
      
      var checkedDep = depContainer.querySelectorAll('.chk-department:checked');
      if (checkedDep.length === 0) { depError.style.setProperty('display', 'block', 'important'); isValid = false; }
      
      var planRows = planItemsTableBody.querySelectorAll('tr');
      if (planRows.length === 0) {
        // Empty plans are now allowed (Catalog Course).
        planItemsError.style.setProperty('display', 'none', 'important');
        if (typeof buildLoadCards === 'function') buildLoadCards();
      } else {
        var hasInvalidPlan = false;
        var combos = new Set();
        planRows.forEach(function(row) {
          var p = row.querySelector('.p-program').value;
          var y = row.querySelector('.p-year').value;
          var s = row.querySelector('.p-semester').value;
          if (!p || !y) {
            row.classList.add('table-danger');
            hasInvalidPlan = true;
          } else {
            row.classList.remove('table-danger');
            var key = p + '_' + y + '_' + s;
            if (combos.has(key)) {
              row.classList.add('table-danger');
              hasInvalidPlan = true;
            }
            combos.add(key);
          }
        });
        if (hasInvalidPlan) {
          planItemsError.textContent = window.T("Please ensure all plan items have a Program and Study Year selected, and there are no duplicates.");
          planItemsError.style.setProperty('display', 'block', 'important');
          isValid = false;
        } else {
          if (typeof buildLoadCards === 'function') buildLoadCards();
        }
      }
    } 
    else if (step === 2) {
      if (!fCode.value.trim()) { fCode.classList.add('is-invalid'); isValid = false; }
      else if (/\s/.test(fCode.value.trim())) { fCode.classList.add('is-invalid'); isValid = false; }
      if (!fNameEn.value.trim()) { fNameEn.classList.add('is-invalid'); isValid = false; }
      if (!fNameAr.value.trim()) { fNameAr.classList.add('is-invalid'); isValid = false; }
    } 
    else if (step === 3) {
      if (!perProgramLoadCards) return isValid;
      var cards = perProgramLoadCards.querySelectorAll('.load-card');
      if (cards.length === 0) {
        // Allow empty cards for unassigned courses
      } else {
        cards.forEach(function(card) {
          var lRaw = card.querySelector('.l-hour-input').value;
          var tRaw = card.querySelector('.t-hour-input').value;
          var pRaw = card.querySelector('.p-hour-input').value;
          
          var l = parseInt(normalizeNumber(lRaw), 10);
          var t = parseInt(normalizeNumber(tRaw), 10);
          var p = parseInt(normalizeNumber(pRaw), 10);
          
          if (isNaN(l)) l = 0;
          if (isNaN(t)) t = 0;
          if (isNaN(p)) p = 0;

          var theoryRoom = card.querySelector('.t-room-input').value;
          var practicalRoom = card.querySelector('.p-room-input').value;
          
          var elL = card.querySelector('.l-hour-input');
          var elT = card.querySelector('.t-hour-input');
          var elP = card.querySelector('.p-hour-input');
          var elTRoom = card.querySelector('.t-room-input');
          var elPRoom = card.querySelector('.p-room-input');
          
          elL.classList.remove('border-danger', 'is-invalid');
          elT.classList.remove('border-danger', 'is-invalid');
          elP.classList.remove('border-danger', 'is-invalid');
          elTRoom.classList.remove('border-danger', 'is-invalid');
          elPRoom.classList.remove('border-danger', 'is-invalid');

          var errors = [];

          if (l < 0 || t < 0 || p < 0) {
            errors.push(window.T("Hours cannot be negative."));
            if (l < 0) elL.classList.add('is-invalid');
            if (t < 0) elT.classList.add('is-invalid');
            if (p < 0) elP.classList.add('is-invalid');
          } else if (l + t + p === 0) {
            errors.push(window.T("At least one hour value is required."));
            elL.classList.add('is-invalid');
            elT.classList.add('is-invalid');
            elP.classList.add('is-invalid');
          } 
          
          if ((l + t > 0) && !theoryRoom) {
             errors.push(window.T("Theory room type is required because Lecture/Tutorial hours are greater than 0."));
             elTRoom.classList.add('is-invalid');
          } 
          if (p > 0 && !practicalRoom) {
             errors.push(window.T("Practical room type is required because Practical hours are greater than 0."));
             elPRoom.classList.add('is-invalid');
          }
          
          var alertDiv = card.querySelector('.card-validation-summary');
          if (!alertDiv) {
             alertDiv = document.createElement('div');
             alertDiv.className = 'card-validation-summary alert alert-danger mt-3 mb-0 p-2 small';
             card.querySelector('.card-body').appendChild(alertDiv);
          }
          
          if (errors.length > 0) {
             var isAr = window.T && window.T("Lecture") === "نظري";
             var fixText = isAr ? "يرجى تصحيح التالي:" : "Please fix the following:";
             alertDiv.innerHTML = '<strong>' + fixText + '</strong><ul class="mb-0 ps-3">' + errors.map(function(e) { return '<li>' + e + '</li>'; }).join('') + '</ul>';
             alertDiv.style.setProperty('display', 'block', 'important');
             card.classList.add('border-danger');
             isValid = false;
          } else {
             alertDiv.style.setProperty('display', 'none', 'important');
             card.classList.remove('border-danger');
          }
        });
      }
    } 
    else if (step === 4) {
      var l = parseInt(fLecture.value) || 0;
      var t = parseInt(fTutorial.value) || 0;
      var p = parseInt(fPractical.value) || 0;
      var theoryHours = l + t;

      if (theoryHours > 0) {
        var checkedTheory = theoryInstContainer ? theoryInstContainer.querySelectorAll('.chk-theory-instructor:checked') : [];
        if (checkedTheory.length === 0) {
          document.getElementById('theory-instructor-error').style.setProperty('display', 'block', 'important');
          isValid = false;
        }
      }

      if (p > 0) {
        var checkedPractical = practicalInstContainer ? practicalInstContainer.querySelectorAll('.chk-practical-instructor:checked') : [];
        if (checkedPractical.length === 0) {
          document.getElementById('practical-instructor-error').style.setProperty('display', 'block', 'important');
          isValid = false;
        }
      }

      var planRows = planItemsTableBody ? planItemsTableBody.querySelectorAll('tr') : [];
      if (planRows.length > 0) {
        var checkedGroups = groupsContainer.querySelectorAll('.chk-group:checked');
        if (checkedGroups.length === 0) {
          groupsError.style.setProperty('display', 'block', 'important');
          isValid = false;
        }
      }
    }

    return isValid;
  }

  function clearValidation() {
    form.querySelectorAll('.is-invalid').forEach(el => el.classList.remove('is-invalid'));
    if (progError) progError.style.setProperty('display', 'none', 'important');
    if (groupsError) groupsError.style.setProperty('display', 'none', 'important');
    if (document.getElementById('theory-instructor-error')) document.getElementById('theory-instructor-error').style.setProperty('display', 'none', 'important');
    if (document.getElementById('practical-instructor-error')) document.getElementById('practical-instructor-error').style.setProperty('display', 'none', 'important');
    if (previewErrorBox) {
      previewErrorBox.classList.add('d-none');
      previewErrorBox.textContent = '';
    }
  }

  function showPreviewError(msg) {
    if (previewErrorBox) {
      previewErrorBox.textContent = msg;
      previewErrorBox.classList.remove('d-none');
    }
  }

  // Next and Back navigation clicks
  btnNext.addEventListener('click', function () {
    if (validateStep(currentStep)) {
      showStep(currentStep + 1);
    }
  });

  btnPrev.addEventListener('click', function () {
    showStep(currentStep - 1);
  });

  // ==========================================
  // DYNAMIC CALCULATIONS & CASCADES
  // ==========================================
  // 1. College -> Department Cascade
  colContainer.addEventListener('change', function (e) {
    if (e.target.classList.contains('chk-college')) {
      var checkedCol = Array.from(colContainer.querySelectorAll('.chk-college:checked')).map(cb => cb.value);
      var items = depContainer.querySelectorAll('.department-item');
      items.forEach(function (el) {
        var parentCollId = el.getAttribute('data-college-id');
        if (checkedCol.length === 0 || checkedCol.includes(parentCollId)) {
          el.style.display = '';
        } else {
          el.style.display = 'none';
          var chk = el.querySelector('.chk-department');
          if (chk) chk.checked = false;
        }
      });
      // trigger department change to cascade down
      depContainer.dispatchEvent(new Event('change', { bubbles: true }));
    }
  });

  // 2. Department -> Programs Checklist Cascade
  depContainer.addEventListener('change', function (e) {
    var checkedDep = Array.from(depContainer.querySelectorAll('.chk-department:checked')).map(cb => cb.value);
    var items = progContainer.querySelectorAll('.program-item');
    items.forEach(function (el) {
      var itemDeptId = el.getAttribute('data-dept-id');
      if (checkedDep.length === 0 || checkedDep.includes(itemDeptId)) {
        el.style.display = '';
      } else {
        el.style.display = 'none';
        var chk = el.querySelector('.chk-program');
        if (chk) chk.checked = false;
      }
    });

    updateStudyYearOptions();
    fetchGroups();
  });

  // 3. Programs Checklist -> Study Year options & Cascade Trigger
  progContainer.addEventListener('change', function (e) {
    if (e.target.classList.contains('chk-program')) {
      updateStudyYearOptions();
      fetchGroups();
    }
  });

  function buildLoadCards() {
    if (!perProgramLoadCards || !loadCardTemplate) return;
    var planRows = planItemsTableBody.querySelectorAll('tr');
    var existingCards = perProgramLoadCards.querySelectorAll('.load-card');
    
    // Map existing cards to preserve data
    var cardDataMap = {};
    existingCards.forEach(function(c) {
       var key = c.getAttribute('data-key');
       cardDataMap[key] = {
           l: c.querySelector('.l-hour-input').value,
           t: c.querySelector('.t-hour-input').value,
           p: c.querySelector('.p-hour-input').value,
           tr: c.querySelector('.t-room-input').value,
           pr: c.querySelector('.p-room-input').value
       };
    });

    perProgramLoadCards.innerHTML = '';
    if (planItemsHiddenInputs) planItemsHiddenInputs.innerHTML = ''; // Clear legacy hidden inputs
    
    if (planRows.length === 0) {
        if (loadCardsEmpty) loadCardsEmpty.classList.remove('d-none');
        updateSessionPreview();
        return;
    }
    if (loadCardsEmpty) loadCardsEmpty.classList.add('d-none');

    planRows.forEach(function(row, i) {
       var pId = row.querySelector('.p-program').value;
       var pName = row.querySelector('.p-program').options[row.querySelector('.p-program').selectedIndex]?.text || '';
       var y = row.querySelector('.p-year').value;
       var sId = row.querySelector('.p-semester').value;
       
       if (!pId || !y) return; // Skip invalid

       var key = pId + '_' + y + '_' + sId;
       var clone = loadCardTemplate.content.cloneNode(true);
       
       var cardDiv = clone.querySelector('.load-card');
       cardDiv.setAttribute('data-index', i);
       cardDiv.setAttribute('data-key', key);
       
       clone.querySelector('.p-title-text').textContent = pName;
       clone.querySelector('.p-year-badge').textContent = window.T('Year') + ' ' + y;
       
       // Hidden inputs
       clone.querySelector('.h-program-id').value = pId;
       clone.querySelector('.h-study-year').value = y;
       clone.querySelector('.h-semester-id').value = sId;
       
       // Update names for binding
       clone.querySelector('.l-hour-input').name = 'PlanItems[' + i + '].LectureHours';
       clone.querySelector('.t-hour-input').name = 'PlanItems[' + i + '].TutorialHours';
       clone.querySelector('.p-hour-input').name = 'PlanItems[' + i + '].PracticalHours';
       clone.querySelector('.t-room-input').name = 'PlanItems[' + i + '].TheoryRoomType';
       clone.querySelector('.p-room-input').name = 'PlanItems[' + i + '].PracticalRoomType';
       clone.querySelector('.h-program-id').name = 'PlanItems[' + i + '].ProgramId';
       clone.querySelector('.h-study-year').name = 'PlanItems[' + i + '].StudyYear';
       clone.querySelector('.h-semester-id').name = 'PlanItems[' + i + '].SemesterId';
       clone.querySelector('.h-is-active').name = 'PlanItems[' + i + '].IsActive';
       
       // Restore previous values if they exist
       if (cardDataMap[key]) {
           clone.querySelector('.l-hour-input').value = cardDataMap[key].l;
           clone.querySelector('.t-hour-input').value = cardDataMap[key].t;
           clone.querySelector('.p-hour-input').value = cardDataMap[key].p;
           clone.querySelector('.t-room-input').value = cardDataMap[key].tr;
           clone.querySelector('.p-room-input').value = cardDataMap[key].pr;
       } else if (row.hasAttribute('data-l')) {
           // Hydration logic from edit-loaded
           clone.querySelector('.l-hour-input').value = row.getAttribute('data-l');
           clone.querySelector('.t-hour-input').value = row.getAttribute('data-t');
           clone.querySelector('.p-hour-input').value = row.getAttribute('data-p');
           clone.querySelector('.t-room-input').value = row.getAttribute('data-tr');
           clone.querySelector('.p-room-input').value = row.getAttribute('data-pr');
       }

       perProgramLoadCards.appendChild(clone);
    });
    
    // Bind events
    perProgramLoadCards.querySelectorAll('.l-hour-input, .t-hour-input, .p-hour-input, .t-room-input, .p-room-input').forEach(function(inp) {
        inp.addEventListener('input', handleHourInput);
        inp.addEventListener('change', updateSessionPreview);
    });

    updateSessionPreview();
  }

  if (btnApplyLoadToAll) {
      btnApplyLoadToAll.addEventListener('click', function() {
          var cards = perProgramLoadCards.querySelectorAll('.load-card');
          if (cards.length <= 1) return;
          var first = cards[0];
          var l = first.querySelector('.l-hour-input').value;
          var t = first.querySelector('.t-hour-input').value;
          var p = first.querySelector('.p-hour-input').value;
          var tr = first.querySelector('.t-room-input').value;
          var pr = first.querySelector('.p-room-input').value;

          for (var i = 1; i < cards.length; i++) {
              cards[i].querySelector('.l-hour-input').value = l;
              cards[i].querySelector('.t-hour-input').value = t;
              cards[i].querySelector('.p-hour-input').value = p;
              cards[i].querySelector('.t-room-input').value = tr;
              cards[i].querySelector('.p-room-input').value = pr;
          }
          updateSessionPreview();
      });
  }

  function updateStudyYearOptions() {
    var checked = progContainer.querySelectorAll('.chk-program:checked');
    var maxDuration = 4; // default fallback

    if (checked.length > 0) {
      maxDuration = 0;
      checked.forEach(function (el) {
        var duration = parseInt(el.closest('.program-item').getAttribute('data-duration')) || 4;
        if (duration > maxDuration) maxDuration = duration;
      });
    }

    // Preserve selected study year if valid
    var currentYear = fStudyYear.value;
    var html = '<option value="">— ' + window.T('Select Year') + ' —</option>';
    for (var y = 1; y <= maxDuration; y++) {
      html += '<option value="' + y + '">' + y + '</option>';
    }
    fStudyYear.innerHTML = html;

    if (currentYear && parseInt(currentYear) <= maxDuration) {
      fStudyYear.value = currentYear;
    } else {
      fStudyYear.value = '';
    }
  }

  // Code Generation
  var btnGenerateCode = document.getElementById('btnGenerateCode');
  if (btnGenerateCode) {
    btnGenerateCode.addEventListener('click', function() {
      var prefix = "CRS";
      var checkedProgs = progContainer.querySelectorAll('.chk-program:checked');
      if (checkedProgs.length > 0) {
        var progLabel = checkedProgs[0].closest('.program-item').querySelector('label').textContent;
        var match = progLabel.match(/\(([^)]+)\)/);
        if (match) prefix = match[1];
      }
      var randomNum = Math.floor(100 + Math.random() * 900);
      fCode.value = prefix + randomNum;
      fCode.dispatchEvent(new Event('input'));
      fCode.classList.remove('is-invalid');
    });
  }

  // Fetch groups dynamically when Semester or Study Year changes
  semContainer.addEventListener('change', function(e) {
    if (e.target.classList.contains('chk-semester')) fetchGroups();
  });
  fStudyYear.addEventListener('change', fetchGroups);

  // 4. Hours Change -> Live Session Calculation Preview
  function normalizeNumber(val) {
    if (val == null) return '';
    let str = val.toString();
    str = str.replace(/[٠١٢٣٤٥٦٧٨٩]/g, function (d) {
      return d.charCodeAt(0) - 1632;
    }).replace(/[۰۱۲۳۴۵۶۷۸۹]/g, function (d) {
      return d.charCodeAt(0) - 1776;
    });
    return str.replace(/[^0-9]/g, '');
  }

  function handleHourInput(e) {
    if (!e.target.classList.contains('l-hour-input') && 
        !e.target.classList.contains('t-hour-input') && 
        !e.target.classList.contains('p-hour-input')) {
        return;
    }
    var raw = e.target.value;
    var normalized = normalizeNumber(raw);
    if (raw !== normalized) {
      var pos = e.target.selectionStart;
      e.target.value = normalized;
      if (e.target.setSelectionRange && pos !== null) {
          var newPos = Math.max(0, pos - (raw.length - normalized.length));
          e.target.setSelectionRange(newPos, newPos);
      }
    }
    var card = e.target.closest('.load-card');
    if (card) {
      updateProgramPreview(card);
    }
    updateSessionPreview();
  }

  if (perProgramLoadCards) {
      perProgramLoadCards.addEventListener('input', handleHourInput);
  }
  if (fLecture) fLecture.addEventListener('input', handleHourInput);
  if (fTutorial) fTutorial.addEventListener('input', handleHourInput);
  if (fPractical) fPractical.addEventListener('input', handleHourInput);

  function updateProgramPreview(card) {
    if (!card) return;
    var l = parseInt(normalizeNumber(card.querySelector('.l-hour-input').value), 10) || 0;
    var t = parseInt(normalizeNumber(card.querySelector('.t-hour-input').value), 10) || 0;
    var p = parseInt(normalizeNumber(card.querySelector('.p-hour-input').value), 10) || 0;
    
    var theoryHours = l + t;
    var theorySessions = theoryHours > 0 ? Math.ceil(theoryHours / 2.0) : 0;
    var practicalSessions = p > 0 ? Math.ceil(p / 2.0) : 0;
    var totalSessions = theorySessions + practicalSessions;
    
    var elTheoryHours = card.querySelector('.prog-preview-theory-hours');
    var elTheorySessions = card.querySelector('.prog-preview-theory-sessions');
    var elPracticalHours = card.querySelector('.prog-preview-practical-hours');
    var elPracticalSessions = card.querySelector('.prog-preview-practical-sessions');
    var elTotalSessions = card.querySelector('.prog-preview-total-sessions');
    
    if (elTheoryHours) elTheoryHours.textContent = theoryHours;
    if (elTheorySessions) elTheorySessions.textContent = theorySessions;
    if (elPracticalHours) elPracticalHours.textContent = p;
    if (elPracticalSessions) elPracticalSessions.textContent = practicalSessions;
    if (elTotalSessions) elTotalSessions.textContent = totalSessions;
  }

  function updateSessionPreview() {
    if (!perProgramLoadCards) return;
    var cards = perProgramLoadCards.querySelectorAll('.load-card');
    
    var maxL = 0, maxT = 0, maxP = 0;
    var theoryRoom = '';
    var practicalRoom = '';

    cards.forEach(function(card) {
       updateProgramPreview(card);
       var l = parseInt(normalizeNumber(card.querySelector('.l-hour-input').value), 10) || 0;
       var t = parseInt(normalizeNumber(card.querySelector('.t-hour-input').value), 10) || 0;
       var p = parseInt(normalizeNumber(card.querySelector('.p-hour-input').value), 10) || 0;
       if (l > maxL) maxL = l;
       if (t > maxT) maxT = t;
       if (p > maxP) maxP = p;
       
       if (!theoryRoom && card.querySelector('.t-room-input').value) theoryRoom = card.querySelector('.t-room-input').value;
       if (!practicalRoom && card.querySelector('.p-room-input').value) practicalRoom = card.querySelector('.p-room-input').value;
    });

    // Backwards compatibility for Step 4 & Summary
    if (fLecture) fLecture.value = maxL;
    if (fTutorial) fTutorial.value = maxT;
    if (fPractical) fPractical.value = maxP;
    if (fTheoryRoom && theoryRoom) fTheoryRoom.value = theoryRoom;
    if (fPracticalRoom && practicalRoom) fPracticalRoom.value = practicalRoom;

    var theoryHours = maxL + maxT;

    clearValidation();

    var theorySection = document.getElementById('theory-instructors-section');
    var practicalSection = document.getElementById('practical-instructors-section');
    
    if (theoryHours > 0) {
      if (theorySection) {
        theorySection.style.display = 'block';
        if (theoryInstContainer) theoryInstContainer.querySelectorAll('.chk-theory-instructor').forEach(cb => cb.disabled = false);
      }
    } else {
      if (theorySection) {
        theorySection.style.display = 'none';
        if (theoryInstContainer) theoryInstContainer.querySelectorAll('.chk-theory-instructor').forEach(cb => { cb.checked = false; cb.disabled = true; });
      }
    }
    
    if (maxP > 0) {
      if (practicalSection) {
        practicalSection.style.display = 'block';
        if (practicalInstContainer) practicalInstContainer.querySelectorAll('.chk-practical-instructor').forEach(cb => cb.disabled = false);
      }
    } else {
      if (practicalSection) {
        practicalSection.style.display = 'none';
        if (practicalInstContainer) practicalInstContainer.querySelectorAll('.chk-practical-instructor').forEach(cb => { cb.checked = false; cb.disabled = true; });
      }
    }
  }

  // ==========================================
  // FETCH GROUPS FROM BACKEND
  // ==========================================
  function buildHiddenPlanInputs() {
    var html = '';
    var planRows = planItemsTableBody.querySelectorAll('tr');
    planRows.forEach(function(row, i) {
      var p = row.querySelector('.p-program').value;
      var y = row.querySelector('.p-year').value;
      var s = row.querySelector('.p-semester').value;
      
      html += '<input type="hidden" name="PlanItems[' + i + '].ProgramId" value="' + p + '" />';
      html += '<input type="hidden" name="PlanItems[' + i + '].StudyYear" value="' + y + '" />';
      if (s) {
        html += '<input type="hidden" name="PlanItems[' + i + '].SemesterId" value="' + s + '" />';
      }
      html += '<input type="hidden" name="PlanItems[' + i + '].IsActive" value="true" />';
    });
    planItemsHiddenInputs.innerHTML = html;
  }

  function togglePlanItemsEmptyState() {
    var planRowsCount = planItemsTableBody ? planItemsTableBody.querySelectorAll('tr').length : 0;
    var table = document.getElementById('planItemsTable');
    var emptyState = document.getElementById('planItemsEmptyState');
    var loadCardsEmptyState = document.getElementById('load-cards-empty-state');
    var loadCardsInitialState = document.getElementById('load-cards-initial-state');
    var groupsEmpty = document.getElementById('groups-empty');
    var groupsLoading = document.getElementById('groups-loading');
    
    if (planRowsCount === 0) {
      if (table) table.style.display = 'none';
      if (emptyState) emptyState.style.display = 'block';
      if (loadCardsEmptyState) loadCardsEmptyState.style.display = 'block';
      if (loadCardsInitialState) loadCardsInitialState.style.display = 'none';
      if (groupsEmpty && (!groupsLoading || groupsLoading.classList.contains('d-none'))) {
        groupsEmpty.style.display = 'block';
      }
    } else {
      if (table) table.style.display = 'table';
      if (emptyState) emptyState.style.display = 'none';
      if (loadCardsEmptyState) loadCardsEmptyState.style.display = 'none';
      if (loadCardsInitialState) loadCardsInitialState.style.display = 'block';
    }
  }

  if (btnAddPlanItem) {
    btnAddPlanItem.addEventListener('click', function() {
      var clone = planItemTemplate.content.cloneNode(true);
      planItemsTableBody.appendChild(clone);
      planItemsError.style.setProperty('display', 'none', 'important');
      togglePlanItemsEmptyState();
    });
  }

  if (planItemsTableBody) {
    planItemsTableBody.addEventListener('click', function(e) {
      if (e.target.closest('.btn-remove-plan')) {
        e.target.closest('tr').remove();
        togglePlanItemsEmptyState();
        if (typeof buildLoadCards === 'function') buildLoadCards();
        fetchGroups();
      }
    });
    
    planItemsTableBody.addEventListener('change', function(e) {
      if (e.target.classList.contains('p-program') || e.target.classList.contains('p-year') || e.target.classList.contains('p-semester')) {
        fetchGroups();
      }
    });
  }

  function fetchGroups() {
    var planRows = planItemsTableBody.querySelectorAll('tr');
    var planData = [];
    var valid = false;
    planRows.forEach(function(row) {
      var p = parseInt(row.querySelector('.p-program').value);
      var y = parseInt(row.querySelector('.p-year').value);
      var s = parseInt(row.querySelector('.p-semester').value);
      if (p > 0 && y > 0) {
        var item = { programId: p, studyYear: y };
        if (s > 0) item.semesterId = s;
        planData.push(item);
        valid = true;
      }
    });
    
    if (!valid) {
      groupsContainer.innerHTML = '';
      groupsEmpty.classList.remove('d-none');
      return;
    }

    groupsEmpty.classList.add('d-none');
    groupsContainer.innerHTML = '';
    groupsLoading.classList.remove('d-none');

    var url = '/Courses/GetGroupsByPlan';
    var token = form.querySelector('input[name="__RequestVerificationToken"]')?.value;

    fetch(url, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'RequestVerificationToken': token || ''
      },
      body: JSON.stringify(planData)
    })
      .then(r => r.json())
      .then(groups => {
        groupsLoading.classList.add('d-none');
        if (groups.length === 0) {
          groupsEmpty.textContent = window.T('No student groups match the selected program, semester, and study year.');
          groupsEmpty.classList.remove('d-none');
          return;
        }
        
        // Group by program name
        var byProgram = {};
        groups.forEach(function (g) {
          if (!byProgram[g.programName]) byProgram[g.programName] = [];
          byProgram[g.programName].push(g);
        });

        var html = '<div class="col-12 mb-2"><span class="badge bg-info text-dark border"><i class="bi bi-info-circle me-1"></i>' + groups.length + ' ' + utsEscapeHtml(window.T('groups available')) + '</span></div>';
        for (var progName in byProgram) {
          html += '<div class="col-12 mt-2"><div class="fw-semibold text-primary small border-bottom pb-1 mb-2">' + utsEscapeHtml(progName) + '</div></div>';
          byProgram[progName].forEach(function (g) {
            var isChecked = currentSelectedGroupIds.includes(g.id.toString()) ? 'checked' : '';
            var safeName = utsEscapeHtml(g.name);
            var safeCode = utsEscapeHtml(g.code);
            var safeYear = utsEscapeHtml(g.year);
            var safeSec = utsEscapeHtml(g.section);
            var safeCnt = utsEscapeHtml(g.studentsCount);
            var label = safeName + ' (' + safeCode + ') &mdash; <span class="text-muted small">' + 
                        utsEscapeHtml(window.T('Yr:')) + ' ' + safeYear + 
                        ', ' + utsEscapeHtml(window.T('Sec:')) + ' ' + safeSec + 
                        ', ' + utsEscapeHtml(window.T('Std:')) + ' ' + safeCnt + '</span>';
            
            html += '<div class="col-md-6 group-item">' +
                    '<div class="form-check">' +
                    '<input class="form-check-input chk-group" type="checkbox" name="GroupIds" value="' + Number(g.id) + '" id="grp_' + Number(g.id) + '" ' + isChecked + ' />' +
                    '<label class="form-check-label d-block text-truncate" for="grp_' + Number(g.id) + '" title="' + safeName + '">' + label + '</label>' +
                    '</div></div>';
          });
        }
        groupsContainer.innerHTML = html;
        filterGroupsList(); // Apply current search if exists
      })
      .catch(e => {
        groupsLoading.classList.add('d-none');
        groupsEmpty.textContent = window.T('Failed to load student groups.');
        groupsEmpty.classList.remove('d-none');
      });
  }

  // ==========================================
  // WIZARD REVIEW STEP SUMMARY GENERATOR
  // ==========================================
  function buildSummary() {
    var lang = document.documentElement.lang;

    // Academic & Basic info
    var checkedCol = Array.from(colContainer.querySelectorAll('.chk-college:checked')).map(cb => cb.closest('.college-item').querySelector('label').textContent.trim());
    document.getElementById('sum-college').textContent = checkedCol.length > 0 ? checkedCol.join(' · ') : '---';

    var checkedDep = Array.from(depContainer.querySelectorAll('.chk-department:checked')).map(cb => cb.closest('.department-item').querySelector('label').textContent.trim());
    document.getElementById('sum-department').textContent = checkedDep.length > 0 ? checkedDep.join(' · ') : '---';

    document.getElementById('sum-semester').textContent = '---';
    document.getElementById('sum-study-year').textContent = '---';

    var activeText = fActive.checked ? window.T('Active') : window.T('Inactive');
    var activeClass = fActive.checked ? 'text-success fw-bold' : 'text-danger fw-bold';
    document.getElementById('sum-status').innerHTML = '<span class="' + activeClass + '">' + activeText + '</span>';

    var planRowsCount = planItemsTableBody.querySelectorAll('tr').length;
    document.getElementById('sum-programs').textContent = planRowsCount + ' ' + window.T('plan item(s)');

    document.getElementById('sum-code').textContent = fCode.value || '---';
    document.getElementById('sum-name-en').textContent = fNameEn.value || '---';
    document.getElementById('sum-name-ar').textContent = fNameAr.value || '---';

    // Hours & room types (Summary logic from first plan item)
    var cards = perProgramLoadCards ? perProgramLoadCards.querySelectorAll('.load-card') : [];
    if (cards.length > 0) {
        document.getElementById('sum-lecture').textContent = cards[0].querySelector('.l-hour-input').value || '0';
        document.getElementById('sum-tutorial').textContent = cards[0].querySelector('.t-hour-input').value || '0';
        document.getElementById('sum-practical').textContent = cards[0].querySelector('.p-hour-input').value || '0';
        
        var tRoom = cards[0].querySelector('.t-room-input');
        var pRoom = cards[0].querySelector('.p-room-input');
        document.getElementById('sum-theory-room').textContent = tRoom.options[tRoom.selectedIndex]?.text || 'LectureHall';
        document.getElementById('sum-practical-room').textContent = pRoom.options[pRoom.selectedIndex]?.text || 'Lab';
    } else {
        document.getElementById('sum-lecture').textContent = fLecture ? fLecture.value : '0';
        document.getElementById('sum-tutorial').textContent = fTutorial ? fTutorial.value : '0';
        document.getElementById('sum-practical').textContent = fPractical ? fPractical.value : '0';

        document.getElementById('sum-theory-room').textContent = fTheoryRoom ? (fTheoryRoom.options[fTheoryRoom.selectedIndex]?.text || 'LectureHall') : 'LectureHall';
        document.getElementById('sum-practical-room').textContent = fPracticalRoom ? (fPracticalRoom.options[fPracticalRoom.selectedIndex]?.text || 'Lab') : 'Lab';
    }

    var yesNo = function (checked) { return checked ? window.T('Yes') : window.T('No'); };
    document.getElementById('sum-projector').textContent = yesNo(cReqProj.checked);
    document.getElementById('sum-computers').textContent = yesNo(cReqComp.checked);

    // Instructors & groups
    var checkedTheoryInsts = theoryInstContainer ? Array.from(theoryInstContainer.querySelectorAll('.chk-theory-instructor:checked')).map(cb => cb.closest('.instructor-item').querySelector('label').textContent.trim()) : [];
    var checkedPracticalInsts = practicalInstContainer ? Array.from(practicalInstContainer.querySelectorAll('.chk-practical-instructor:checked')).map(cb => cb.closest('.instructor-item').querySelector('label').textContent.trim()) : [];
    
    var instText = [];
    if (checkedTheoryInsts.length > 0) instText.push(window.T('Theory') + ': ' + checkedTheoryInsts.join(', '));
    if (checkedPracticalInsts.length > 0) instText.push(window.T('Practical') + ': ' + checkedPracticalInsts.join(', '));
    document.getElementById('sum-instructors').textContent = instText.length > 0 ? instText.join(' | ') : window.T('Not assigned');

    var checkedGroups = Array.from(groupsContainer.querySelectorAll('.chk-group:checked')).map(cb => cb.closest('.group-item').querySelector('label').textContent.split(' \u2014 ')[0].trim());
    document.getElementById('sum-groups').textContent = checkedGroups.length > 0 ? checkedGroups.join(', ') : '---';
  }

  // ==========================================
  // EDIT ACTION HYDRATION / LISTENERS
  // ==========================================
  form.addEventListener('edit-loaded', function (e) {
    var data = e.detail;

    // Ensure Course Id is preserved (e.g. when re-opening after server-side validation error)
    var idInput = document.getElementById('course-id');
    if (idInput) idInput.value = data.id ? String(data.id) : '';

    // Reset step
    showStep(1);

    // Set properties
    colContainer.querySelectorAll('.chk-college').forEach(function (cb) {
      cb.checked = data.collegeIds && data.collegeIds.includes(parseInt(cb.value));
    });
    colContainer.dispatchEvent(new Event('change'));

    depContainer.querySelectorAll('.chk-department').forEach(function (cb) {
      cb.checked = data.departmentIds && data.departmentIds.includes(parseInt(cb.value));
    });
    depContainer.dispatchEvent(new Event('change'));

    planItemsTableBody.innerHTML = '';
    if (data.planItems && data.planItems.length > 0) {
      data.planItems.forEach(function(p) {
        var clone = planItemTemplate.content.cloneNode(true);
        clone.querySelector('.p-program').value = p.programId || '';
        clone.querySelector('.p-year').value = p.studyYear || '';
        clone.querySelector('.p-semester').value = p.semesterId || '';
        
        // Inject temporary attributes on the row to hydrate the load cards later
        var row = clone.querySelector('tr') || clone;
        if(row && p.lectureHours !== undefined) {
           row.setAttribute('data-l', p.lectureHours);
           row.setAttribute('data-t', p.tutorialHours);
           row.setAttribute('data-p', p.practicalHours);
           row.setAttribute('data-tr', p.theoryRoomType !== null ? p.theoryRoomType : '');
           row.setAttribute('data-pr', p.practicalRoomType !== null ? p.practicalRoomType : '');
        }
        
        planItemsTableBody.appendChild(clone);
      });
    } else if (data.programIds && data.programIds.length > 0) {
      // Legacy fallback
      data.programIds.forEach(function(pid) {
        var clone = planItemTemplate.content.cloneNode(true);
        clone.querySelector('.p-program').value = pid;
        clone.querySelector('.p-year').value = data.studyYear || '';
        if (data.semesterIds && data.semesterIds.length > 0) {
          clone.querySelector('.p-semester').value = data.semesterIds[0];
        }
        planItemsTableBody.appendChild(clone);
      });
    }

    // Course info
    fCode.value = data.code || '';
    fNameEn.value = data.nameEn || '';
    fNameAr.value = data.nameAr || '';
    fActive.checked = data.isActive;

    // Hours & room types
    fLecture.value = data.lectureHours !== undefined ? data.lectureHours : 0;
    fTutorial.value = data.tutorialHours !== undefined ? data.tutorialHours : 0;
    fPractical.value = data.maxEffectivePracticalHours !== undefined ? data.maxEffectivePracticalHours : (data.practicalHours !== undefined ? data.practicalHours : 0);

    fTheoryRoom.value = data.theoryRoomType !== null && data.theoryRoomType !== undefined ? data.theoryRoomType.toString() : '';
    fPracticalRoom.value = data.practicalRoomType !== null && data.practicalRoomType !== undefined ? data.practicalRoomType.toString() : '';

    cReqProj.checked = data.requiresProjector || false;
    cReqComp.checked = data.requiresComputers || false;

    // Check instructors
    if (theoryInstContainer) {
      theoryInstContainer.querySelectorAll('.chk-theory-instructor').forEach(function (cb) {
        cb.checked = data.theoryInstructorIds && data.theoryInstructorIds.includes(parseInt(cb.value));
      });
    }
    if (practicalInstContainer) {
      practicalInstContainer.querySelectorAll('.chk-practical-instructor').forEach(function (cb) {
        cb.checked = data.practicalInstructorIds && data.practicalInstructorIds.includes(parseInt(cb.value));
      });
    }

    // Selected groups
    currentSelectedGroupIds = data.groupIds ? data.groupIds.map(id => id.toString()) : [];
    
    if (typeof buildLoadCards === 'function') buildLoadCards(); // Force generation from the hydrated attributes

    updateSessionPreview();
    fetchGroups();
    togglePlanItemsEmptyState();
  });

  // Modal show logic for ADD action (clear form)
  modalEl.addEventListener('show.bs.modal', function (e) {
    // Only clear if adding a new course (trigger button doesn't have edit class)
    var trigger = e.relatedTarget;
    if (trigger && !trigger.classList.contains('btn-edit-entity')) {
      form.reset();
      document.getElementById('course-id').value = '';
      currentSelectedGroupIds = [];
      colContainer.querySelectorAll('.chk-college').forEach(cb => cb.checked = false);
      depContainer.querySelectorAll('.chk-department').forEach(cb => cb.checked = false);
      planItemsTableBody.innerHTML = '';
      if (theoryInstContainer) theoryInstContainer.querySelectorAll('.chk-theory-instructor').forEach(cb => cb.checked = false);
      if (practicalInstContainer) practicalInstContainer.querySelectorAll('.chk-practical-instructor').forEach(cb => cb.checked = false);
      groupsContainer.innerHTML = '';
      groupsEmpty.classList.remove('d-none');
      if (perProgramLoadCards) perProgramLoadCards.innerHTML = '';
      if (loadCardsEmpty) loadCardsEmpty.classList.remove('d-none');
      clearValidation();
      showStep(1);
      togglePlanItemsEmptyState();

      // Trigger default change events
      colContainer.dispatchEvent(new Event('change'));
      depContainer.dispatchEvent(new Event('change'));
      semContainer.dispatchEvent(new Event('change'));
      updateSessionPreview();
    }
  });

  // Search logic
  document.addEventListener('input', function(e) {
    if (e.target.classList.contains('search-instructors')) {
      var targetId = e.target.getAttribute('data-target');
      var container = document.getElementById(targetId);
      if (container) {
        var term = e.target.value;
        filterList(container, '.instructor-item', term);
      }
    }
  });

  if (searchGroups) {
    searchGroups.addEventListener('input', filterGroupsList);
  }

  var searchPrograms = document.getElementById('searchPrograms');
  if (searchPrograms) {
    searchPrograms.addEventListener('input', function() {
      filterList(progContainer, '.program-item', searchPrograms.value);
    });
  }

  function filterGroupsList() {
    filterList(groupsContainer, '.group-item', searchGroups.value);
  }

  function filterList(container, itemSelector, query) {
    if (!container) return;
    var q = query.toLowerCase();
    var items = container.querySelectorAll(itemSelector);
    items.forEach(function (el) {
      var label = el.querySelector('label').textContent.toLowerCase();
      if (label.includes(q)) el.style.display = '';
      else el.style.display = 'none';
    });
  }

  // Select/Clear groups buttons
  if (btnSelectAllGroups) {
    btnSelectAllGroups.addEventListener('click', function () {
      var visibleCheckboxes = Array.from(groupsContainer.querySelectorAll('.group-item')).filter(el => el.style.display !== 'none').map(el => el.querySelector('.chk-group'));
      visibleCheckboxes.forEach(cb => { cb.checked = true; addToSelection(cb.value); });
      groupsError.style.setProperty('display', 'none', 'important');
    });
  }

  if (btnClearGroups) {
    btnClearGroups.addEventListener('click', function () {
      var visibleCheckboxes = Array.from(groupsContainer.querySelectorAll('.group-item')).filter(el => el.style.display !== 'none').map(el => el.querySelector('.chk-group'));
      visibleCheckboxes.forEach(cb => { cb.checked = false; removeFromSelection(cb.value); });
    });
  }

  groupsContainer.addEventListener('change', function(e) {
    if (e.target.classList.contains('chk-group')) {
      if (e.target.checked) {
        addToSelection(e.target.value);
        groupsError.style.setProperty('display', 'none', 'important');
      } else {
        removeFromSelection(e.target.value);
      }
    }
  });

  function addToSelection(id) {
    if (!currentSelectedGroupIds.includes(id)) currentSelectedGroupIds.push(id);
  }
  function removeFromSelection(id) {
    var idx = currentSelectedGroupIds.indexOf(id);
    if (idx > -1) currentSelectedGroupIds.splice(idx, 1);
  }

  // Force form submit validation matching all wizard steps
  var isConfirmingOverlap = false;

  form.addEventListener('submit', function (e) {
    if (isConfirmingOverlap) return; // Allow submit if already confirmed

    var isAllValid = true;
    for (var s = 1; s < totalSteps; s++) {
      if (!validateStep(s)) {
        showStep(s);
        isAllValid = false;
        e.preventDefault();
        break;
      }
    }

    if (isAllValid) {
      // Check for overlap if both sections are visible
      var l = parseInt(fLecture.value) || 0;
      var t = parseInt(fTutorial.value) || 0;
      var p = parseInt(fPractical.value) || 0;
      var theoryHours = l + t;

      if (theoryHours > 0 && p > 0) {
        var checkedTheory = Array.from(theoryInstContainer.querySelectorAll('.chk-theory-instructor:checked')).map(cb => cb.value);
        var checkedPractical = Array.from(practicalInstContainer.querySelectorAll('.chk-practical-instructor:checked')).map(cb => cb.value);
        
        var overlap = checkedTheory.filter(val => checkedPractical.includes(val));
        if (overlap.length > 0) {
          e.preventDefault();
          
          var msg = window.T && window.T('The same instructor is assigned to both Theory/Tutorial and Practical/Lab sessions.') 
            ? window.T('The same instructor is assigned to both Theory/Tutorial and Practical/Lab sessions.\nThis may cause scheduling conflicts if both components need different teaching staff.\nDo you want to continue?')
            : 'The same instructor is assigned to both Theory/Tutorial and Practical/Lab sessions.\nThis may cause scheduling conflicts if both components need different teaching staff.\nDo you want to continue?';

          if (confirm(msg)) {
            // Append a hidden field to indicate user confirmed, so backend can log it
            var overlapInput = document.createElement('input');
            overlapInput.type = 'hidden';
            overlapInput.name = 'ConfirmedInstructorOverlap';
            overlapInput.value = 'true';
            form.appendChild(overlapInput);
            
            isConfirmingOverlap = true;
            btnSave.querySelector('.btn-text').classList.add('d-none');
            btnSave.querySelector('.btn-loading').classList.remove('d-none');
            btnSave.disabled = true;
            form.submit();
          }
          return;
        }
      }

      btnSave.querySelector('.btn-text').classList.add('d-none');
      btnSave.querySelector('.btn-loading').classList.remove('d-none');
      btnSave.disabled = true;
    }
  });

  // ==========================================
  // VIEW INSTRUCTORS MODAL LOGIC
  // ==========================================
  document.addEventListener('click', function(e) {
    var btn = e.target.closest('.btn-view-instructors');
    if (!btn) return;

    var title = btn.getAttribute('data-title');
    var expectedThCount = parseInt(btn.getAttribute('data-th-count'), 10) || 0;
    var expectedPrCount = parseInt(btn.getAttribute('data-pr-count'), 10) || 0;
    var jsonStr = btn.getAttribute('data-json');
    var data = [];
    try {
      data = JSON.parse(jsonStr);
    } catch(err) {
      console.error("Failed to parse instructors JSON", err);
    }

    document.getElementById('instructorsModalTitle').textContent = title;

    var theoryList = document.getElementById('instructorsModalTheoryList');
    var practicalList = document.getElementById('instructorsModalPracticalList');
    var theorySection = document.getElementById('instructorsModalTheorySection');
    var practicalSection = document.getElementById('instructorsModalPracticalSection');
    
    theoryList.innerHTML = '';
    practicalList.innerHTML = '';

    var theoryCount = 0;
    var practicalCount = 0;

    data.forEach(function(inst) {
      var li = document.createElement('li');
      li.className = 'list-group-item d-flex justify-content-between align-items-center';
      var activeBadge = inst.IsActive === false ? '<span class="badge bg-danger ms-2">Instructor Inactive</span>' : '';
      li.innerHTML = `
        <div>
          <span class="fw-semibold">${utsEscapeHtml(inst.NameEn)}</span>
          <small class="text-muted ms-1">(${utsEscapeHtml(inst.Code)})</small>
          ${activeBadge}
        </div>
        <a href="/Instructors?q=${encodeURIComponent(inst.Code || '')}" class="btn btn-sm btn-outline-secondary" target="_blank">
          <i class="bi bi-eye"></i> View Instructor
        </a>
      `;

      if (inst.SessionType === "Theory" || inst.SessionType === 0 || inst.SessionType === "Tutorial" || inst.SessionType === 2) {
        theoryList.appendChild(li);
        theoryCount++;
      } else if (inst.SessionType === "Practical" || inst.SessionType === 1 || inst.SessionType === "Lab") {
        practicalList.appendChild(li);
        practicalCount++;
      }
    });

    theorySection.style.display = expectedThCount > 0 || theoryCount > 0 ? 'block' : 'none';
    practicalSection.style.display = expectedPrCount > 0 || practicalCount > 0 ? 'block' : 'none';

    if (theoryCount === 0) {
        if (expectedThCount > 0) {
            theoryList.innerHTML = `<li class="list-group-item list-group-item-warning fw-semibold text-warning-emphasis">
              <i class="bi bi-exclamation-triangle"></i> Instructor count mismatch detected.<br>
              <small>The row shows Theory: ${expectedThCount} but no instructor details were loaded.</small>
            </li>`;
        } else {
            theoryList.innerHTML = '<li class="list-group-item text-muted fst-italic">No theory instructors assigned.</li>';
        }
    }

    if (practicalCount === 0) {
        if (expectedPrCount > 0) {
            practicalList.innerHTML = `<li class="list-group-item list-group-item-warning fw-semibold text-warning-emphasis">
              <i class="bi bi-exclamation-triangle"></i> Instructor count mismatch detected.<br>
              <small>The row shows Practical: ${expectedPrCount} but no instructor details were loaded.</small>
            </li>`;
        } else {
            practicalList.innerHTML = '<li class="list-group-item text-muted fst-italic">No practical instructors assigned.</li>';
        }
    }

    // fallback to show at least something if both empty (edge case)
    if (expectedThCount === 0 && expectedPrCount === 0 && theoryCount === 0 && practicalCount === 0) {
        theorySection.style.display = 'block';
        theoryList.innerHTML = '<li class="list-group-item text-muted fst-italic">No instructors assigned.</li>';
    }

    var m = new bootstrap.Modal(document.getElementById('instructorsModal'));
    m.show();
  });

})();
