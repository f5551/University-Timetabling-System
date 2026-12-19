# Premium Academic Operations UI — Design Guide

This document is the **single source of truth** for the visual identity of the
University Timetabling System. Any future page, prompt, feature, or
modification **must** follow this design system and **must not** introduce
inconsistent visual styles.

---

## 1. Identity

**Name:** Premium Academic Operations UI
**Personality:** premium · modern · enterprise · uncluttered · data-dense but breathable
**Inspiration:** Figma · Linear · Vercel · modern SaaS operations dashboards
**Forbidden:** default Bootstrap look, plain admin templates, random colors,
crowded layouts, mixed styles, React/Vue/Angular, or anything that breaks the
ASP.NET Core MVC architecture.

---

## 2. Color Palette

All colors are defined as CSS variables in `wwwroot/css/theme.css`. Always use
the variable, never a raw hex value.

| Role          | Variable                | Hex       |
| ------------- | ----------------------- | --------- |
| Primary       | `--color-primary`       | `#2563EB` |
| Primary 600   | `--color-primary-600`   | `#1D4ED8` |
| Navy 900      | `--navy-900`            | `#071527` |
| Navy 800      | `--navy-800`            | `#0B1B33` |
| Accent (gold) | `--color-accent`        | `#F5B301` |
| Success       | `--color-success`       | `#10B981` |
| Warning       | `--color-warning`       | `#F59E0B` |
| Danger        | `--color-danger`        | `#EF4444` |
| Info          | `--color-info`          | `#06B6D4` |
| App BG        | `--bg-app`              | `#F5F7FB` |
| Card BG       | `--bg-card`             | `#FFFFFF` |
| Text strong   | `--text-strong`         | `#0F172A` |
| Text muted    | `--text-muted`          | `#64748B` |
| Border        | `--border`              | `#E2E8F0` |

**Rules**

- Gold is an **accent only** — never paint full surfaces gold.
- State colors (success / warning / danger / info) are reserved for status
  signals; do not use them for decorative chrome.
- Each state has a paired soft surface (`--color-*-soft`) and ink
  (`--color-*-ink`) — chips & banners must use the soft+ink pair.

---

## 3. Typography

- **English:** `Inter`, weights 400 / 500 / 600 / 700
- **Arabic:** `Cairo` (with `Tajawal` and `IBM Plex Sans Arabic` fallbacks)
- Font selection auto-switches via `html[dir="rtl"] body`.

| Element        | Size  | Weight |
| -------------- | ----- | ------ |
| Page title     | 22 px | 700    |
| Section title  | 15 px | 700    |
| Card title     | 14 px | 600    |
| KPI label      | 11.5  | 600 uppercase |
| KPI value      | 26 px | 700    |
| Table header   | 11.5  | 600 uppercase |
| Body / table   | 13.5  | 400-500 |
| Badge / chip   | 11.5  | 600    |

Always rely on `var(--font-sans)` / `var(--font-arabic)` — never hard-code font
families inside views.

---

## 4. Layout Rules

- App shell = `<div class="app-shell">` containing `<aside class="sidebar">` and
  `<main class="content">`.
- Page width capped at `1600 px` via `.page-wrap`.
- Page padding: `24px 28px 60px` (responsive shrinks at 1024 px and 820 px).
- Sticky `.topbar` (height 58 px) above every page.
- Every page **must** start with a `.page-header` (title + subtitle + actions)
  or, on the dashboard, a `.dash-hero`.

---

## 5. Sidebar Rules

- Dark gradient (`--navy-900` → `--navy-800`).
- Brand block = `.brand-icon-box` (gold square) + brand title + sub-label.
- Nav grouped under `.nav-section` headers: **Overview · Academic · Resources ·
  Configuration · System**.
- Active link uses a left gold bar (`::before`) + soft blue background; never
  a flat color block.
- Sidebar footer holds avatar + username + dedicated `.btn-logout` (turns red
  on hover).
- At ≤ 820 px sidebar collapses to icon-only (`var(--sidebar-w-collapsed)`).

---

## 6. Card Rules

- Base class: `.card` — white surface, 16 px radius, soft `--shadow-xs`,
  `--border-soft` border. Hover lifts to `--shadow-sm`.
- KPI cards: `.kpi-card` with optional state modifier
  (`.success | .warning | .danger | .info | .accent | .primary`) — adds a
  3-px gradient strip on top + a tinted icon tile in the corner.
- Section pattern:
  ```html
  <div class="section">
    <div class="section-header">
      <h3 class="section-title"><i class="bi bi-..."></i> Title</h3>
      <span class="section-sub">helper text</span>
    </div>
    <div class="card"> ... </div>
  </div>
  ```

---

## 7. Table Rules

- Tables always live **inside a `.card`**.
- Card-header is a `.toolbar` with search + filter selects + view toggle on
  the right.
- Header cells: uppercase, 11.5 px, muted, on `--bg-subtle`.
- Rows: 12 px vertical padding, soft 1 px divider, `--bg-subtle` on hover.
- Action column uses `.btn-icon` (32 × 32 squares) — never raw `btn btn-sm` of
  different shapes.
- Empty state must use `.empty-state` (icon + title + description).

---

## 8. Button Rules

| Variant            | Class                  | Use                              |
| ------------------ | ---------------------- | -------------------------------- |
| Primary (Royal)    | `.btn-primary`         | Default action / submit          |
| Accent (Gold)      | `.btn-accent`          | "Add new", featured CTA          |
| Secondary / Ghost  | `.btn-outline-secondary` | Cancel, secondary actions      |
| Outline Primary    | `.btn-outline-primary` | Inline tertiary action           |
| Danger             | `.btn-danger`          | Destructive confirm              |
| Outline Danger     | `.btn-outline-danger`  | Row delete                       |
| Icon button        | `.btn-icon` (+ `.danger`) | Row actions                   |

- All buttons share radius `--radius-sm`, 8 × 14 padding, icon + label gap 7 px.
- Focus ring: `0 0 0 3px rgba(37,99,235,.18)`.
- Lift (`translateY(-1px)`) on hover for primary/accent.

---

## 9. Badge & Status Rules

- Use `.badge-status badge-<status-lowercase>` for entity status chips.
- All chips have a soft background, ink-color text, 1 px tinted border, and a
  small pulse dot (`::before`).
- Mapping (defined once in `components.css` — never override per-view):

| Status                      | Theme                               |
| --------------------------- | ----------------------------------- |
| Ready / Active / Current / Completed | success-soft + success-ink |
| Upcoming                    | info-soft + info-ink                |
| Inactive                    | bg-muted + text-muted               |
| Has Conflicts / Missing Data / Overloaded | danger-soft + danger-ink |
| Overused / Heavy Load       | warning-soft + warning-ink          |
| Unused / Has Gaps           | violet-soft + violet-ink            |
| Low Occupancy / Incomplete / Unscheduled | warning-soft + warning-ink |

Feature/amenity tags use `.badge-feature` (soft-blue pill, no dot).

---

## 10. Form & Modal Rules

- Modals: 16 px radius, `--shadow-lg`, gradient-light footer.
- Modal title pattern: 32 × 32 blue tile + title + optional `.modal-subtitle`.
- Section heads inside long forms: `.modal-section-title` (uppercase blue
  micro-label with trailing line).
- Inputs: 38 px height, soft border, focus ring `rgba(37,99,235,.14)`, error
  variant `.is-invalid` switches to danger ring.
- Toggle: `.form-switch` — primary blue when checked.
- Group fields into form sections: **Basic Information**, **Academic Scope**,
  **Scheduling Requirements**, **Location**, **Features**, **Settings**.

---

## 11. Inline Details Rules

- Triggered by `.toggle-btn` (round 26 px chip — turns blue & rotates on open).
- Detail row uses `.row-detail` + `.detail-target` (gradient subtle background,
  2 px primary top border, fade-in animation).
- Layout inside detail panel:
  1. `.detail-summary-grid` — small KPI cards
  2. `.detail-section-title` headings (uppercase muted)
  3. lists / tables / issue chips
- Loading: insert `.skeleton .skeleton-line` placeholders during AJAX fetch.

---

## 12. Empty State Rules

```html
<div class="empty-state">
  <i class="bi bi-..."></i>
  <div class="empty-title">No conflicts detected</div>
  <div class="empty-desc">Generate the timetable to see allocations here.</div>
</div>
```

Never leave a blank table body or a bare "No data" string.

---

## 13. Loading & Micro-interactions

- AJAX loading → `.skeleton` shimmer, never a generic spinner alone.
- Hover transitions: `var(--t-base)` (0.18 s ease).
- Card hover: lifts 1 px + soft shadow.
- Modal: Bootstrap fade is fine — do not add extra animations.
- Building / floor blocks: smooth chevron rotate on collapse.

---

## 14. CSS File Organization

| File                     | Responsibility                                |
| ------------------------ | --------------------------------------------- |
| `wwwroot/css/theme.css`      | Tokens (colors, radii, shadows, typography) |
| `wwwroot/css/layout.css`     | App shell, sidebar, topbar, page header     |
| `wwwroot/css/components.css` | Cards, tables, buttons, badges, forms, modals, inline details, empty states, loaders |
| `wwwroot/css/dashboard.css`  | Dashboard hero, semester banner, readiness, activity, heatmap |
| `wwwroot/css/pages.css`      | Login, building/floor/room cards, view toggle, timetable grid |
| `wwwroot/css/site.css`       | Legacy shim (kept for backwards compatibility — do not add styles here) |

Loaded in this order via `_Layout.cshtml`. Do **not** write CSS inside Razor
views except for one-off layout fixes; reuse the system classes instead.

---

## 15. Future-Development Rule

> **Any future page, prompt, feature, or visual change must conform to this
> Premium Academic Operations UI design system.** New components must reuse
> existing tokens and class patterns. Introducing inconsistent palettes,
> typography, button shapes, or chrome is not acceptable.

When in doubt:

1. Look in `components.css` for an existing pattern.
2. Use a token from `theme.css`.
3. Only extend the system in a shared CSS file — never inline.
