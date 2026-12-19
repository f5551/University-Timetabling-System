# سجل التغييرات والإصدارات | Changelog

جميع التغييرات الجوهرية في **نظام الجدولة الجامعية الذكي (University Timetabling System - UTS)** موثقة في هذا الملف.

---

## [1.0.0] — 2026-12-19

### ✨ الإطلاق الأول الاحترافي (Initial Professional Release)
- **البنية المعمارية النظيفة (Clean Architecture):** 5 مشاريع `.NET 8` منفصلة (`Domain`, `Application`, `Infrastructure`, `SchedulingEngine`, `Web`).
- **محرك الجدولة الذكي ثلاثي المراحل (3-Pass Scheduling Engine):**
  - دعم النوافذ المحمية للكتل النظرية المتتالية (3 ساعات) مع احترام `AllowedGapMinutes`.
  - تقسيم مجموعات المعامل تلقائياً (`Lab Subgroup Splitting`) وربط مدربي العملي.
  - فرض الحد الأقصى لساعات الشعبة يومياً (`MaxHoursPerGroupPerDay`) واستبعاد القاعات خارج الخدمة والمدرسين غير النشطين.
  - اقتراحات إعادة التوازن (`Rebalancing Suggestions`) ومصفوفة تشخيص الجلسات غير المجدولة.
- **دورة الاعتماد الإداري من 3 مراحل:** `رئيس القسم (HoD) ← مسؤول الجودة (Quality Officer) ← عميد الكلية (Dean)` مع التحقق من النطاق (`CollegeId` / `DepartmentId`) وسجل تاريخي كامل.
- **لوحة التحكم والتقارير:** مؤشرات KPIs، الخريطة الحرارية الأسبوعية، إشغال القاعات، العبء التدريسي بالساعات الفعلية، وحجوزات القاعات المنفردة والدورية.
- **الأمان والحوكمة:**
  - ترقية تشفير كلمات المرور إلى **PBKDF2-SHA256** مع `FixedTimeEquals`.
  - حماية CSRF (`[ValidateAntiForgeryToken]`) وتأمين قوالب العرض ضد XSS (`utsEscapeHtml` + `HtmlEncode`).
  - التحويل الكامل للواجهات التفاعلية إلى **Vanilla JavaScript** دون الاعتماد على jQuery.
  - إضافة ملفات الحوكمة (`LICENSE`, `CONTRIBUTING.md`, `SECURITY.md`, `CODE_OF_CONDUCT.md`) وخط فحص البناء التلقائي (`.github/workflows/ci-build.yml`).
