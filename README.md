<div align="center">

![University Timetabling System Banner](assets/screenshots/banner.svg)

# 🎓 نظام جدولة المحاضرات والجداول الجامعية الذكي (UTS)
### University Timetabling System — Enterprise ASP.NET Core MVC Solution

[![.NET 8 CI](https://github.com/f5551/University-Timetabling-System/actions/workflows/ci-build.yml/badge.svg)](https://github.com/f5551/University-Timetabling-System/actions/workflows/ci-build.yml)
[![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET%20Core-MVC-0078D4?style=for-the-badge&logo=csharp&logoColor=white)](https://learn.microsoft.com/aspnet/core/)
[![EF Core 8](https://img.shields.io/badge/EF%20Core-8.0-68217A?style=for-the-badge)](https://learn.microsoft.com/ef/core/)
[![SQL Server](https://img.shields.io/badge/SQL%20Server-Database-CC2927?style=for-the-badge&logo=microsoftsqlserver&logoColor=white)](https://www.microsoft.com/sql-server)
[![Bootstrap 5](https://img.shields.io/badge/Bootstrap-5-7952B3?style=for-the-badge&logo=bootstrap&logoColor=white)](https://getbootstrap.com/)
[![Bilingual](https://img.shields.io/badge/UI-Arabic%20RTL%20%7C%20English%20LTR-f5b800?style=for-the-badge)]()
[![License: All Rights Reserved](https://img.shields.io/badge/License-All%20Rights%20Reserved-dc2626?style=for-the-badge)](LICENSE)

</div>

---

> ## ⚠️ حقوق الملكية وسياسة الاستخدام (Copyright & Usage Policy)
>
> **جميع الحقوق محفوظة بالكامل وحصرياً لمالك المشروع (`All Rights Reserved — View-Only`).**
> - 🚫 **يُمنع منعاً باتاً** نسخ، أو تحميل بغرض إعادة الاستخدام، أو تعديل، أو توزيع، أو بيع، أو استغلال هذا النظام أو أي جزء من كوده البرمجي أو تصميمه في أي مشروع شخصي أو أكاديمي أو تجاري دون إذن كتابي مسبق من المالك.
> - ✅ **الكود متاح للاطلاع فقط (View-Only)**، ويُسمح للآخرين حصرياً بـ **التعليق، الإبلاغ عن الأخطاء (Issues)، وتقديم مقترحات إصلاح (Pull Requests)** لتحسين هذا المستودع نفسه فقط.
> - راجع [`LICENSE`](LICENSE) · [`CONTRIBUTING.md`](CONTRIBUTING.md) · [`SECURITY.md`](SECURITY.md) · [`CODE_OF_CONDUCT.md`](CODE_OF_CONDUCT.md) · [`CHANGELOG.md`](CHANGELOG.md).

---

## 🎯 المشكلة التي يحلها النظام (Problem Statement)

تواجه الكليات والأقسام الأكاديمية في بداية كل فصل دراسي تحدياً معقداً يستغرق أسابيع من العمل اليدوي لإعداد الجداول الدراسية بسبب تداخل عشرات القيود في آنٍ واحد:
- تعارض القاعات والمعامل بين الشعب والبرامج المختلفة (Cross-Timetable Conflicts).
- عدم توافق سعة المعامل مع أعداد الطلاب مما يستلزم تقسيم الشعب إلى مجموعات عملية فرعية (`Lab Subgroups`).
- قيود تفرغ أعضاء هيئة التدريس، والحد الأقصى للساعات اليومية والأسبوعية، والمواد النظرية التي تتطلب فترتين متتاليتين (3 ساعات).
- غياب دورة اعتماد إدارية محوكمة وشفافة بين رئيس القسم ومسؤول الجودة وعميد الكلية.

يقدّم **نظام الجدولة الجامعية الذكي (UTS)** حلاً مؤسسياً متكاملاً يؤتمت عملية التوليد، وكشف التعارضات، واقتراح الحلول البديلة، وإدارة الاعتماد والنشر الرسمي بواجهة ثنائية اللغة (**العربية RTL / الإنجليزية LTR**).

---

## ⚡ مؤشرات الأداء والمميزات التقنية (Key Technical Highlights)

| المجال | الميزة التقنية |
| :--- | :--- |
| **محرك الجدولة (`SchedulingEngine`)** | محرك ثلاثي المراحل (**3-Pass Scheduler**) يدعم النوافذ المحمية للكتل المتتالية (3 ساعات)، وتقسيم المعامل تلقائياً (`Lab Subgroups`)، وفرض `MaxHoursPerGroupPerDay`، ومصفوفة تشخيص واقتراحات إعادة توازن (`Rebalancing Suggestions`). |
| **كشف التعارضات والسلامة** | كشف التعارضات الداخلية والعابرة للجداول (`CrossTimetable`) مع `TimetableHealthTrackingInterceptor` يراقب التعديلات تلقائياً ويمنع الاعتماد قبل حل التعارضات الحرجة. |
| **دورة الاعتماد المحوكمة** | مسار اعتماد من 3 مراحل (`HoD → Quality Officer → Dean`) مقيد بنطاق الكلية والقسم (`CollegeId` / `DepartmentId`) مع سجل إصدارات وتدقيق كامل (`ActivityLogs`). |
| **الأمان والصلاحيات (`RBAC`)** | تشفير كلمات المرور بـ **PBKDF2-SHA256** (100,000 دورة + `FixedTimeEquals`)، وصلاحيات تفصيلية لكل دور ومستخدم، وحماية شاملة ضد **CSRF** و**XSS**. |
| **الواجهات الأمامية (`Frontend`)** | واجهات **Bootstrap 5** و**Vanilla JavaScript** خالصة (بدون jQuery) تدعم الاتجاهين **RTL/LTR** بسلاسة، ولوحة تحكم ذكية مع خريطة حرارية أسبوعية وتقارير قابلة للطباعة وCSV. |

---

## 🖼️ لقطات شاشة حقيقية من النظام (Real Application Screenshots)

### واجهات النظام الفعلية
| صفحة تسجيل الدخول (Login) | لوحة التحكم الذكية (Smart Dashboard) |
| :---: | :---: |
| ![Login Page](assets/screenshots/00-login.png)<br/>*واجهة تسجيل الدخول الآمنة ثنائية اللغة (PBKDF2-SHA256 + Cookie Auth)* | ![Smart Dashboard](assets/screenshots/01-dashboard.png)<br/>*مؤشرات KPIs الحية، نسب الإنجاز، جاهزية البيانات، وحالة الجداول* |

| إدارة الجداول الدراسية (Timetables Management) | شبكة الجدول الجامعي الأسبوعية (Weekly Timetable Grid) |
| :---: | :---: |
| ![Timetables List](assets/screenshots/02-timetables.png)<br/>*قائمة الجداول مع حالة الاعتماد، التوليد، والتعارضات لكل برنامج وسنة* | ![Timetable Grid](assets/screenshots/03-timetable-grid.png)<br/>*العرض الشبكي للجدول الدراسي (نظري/عملي، مجموعات المعامل، والتعديل اليدوي)* |

| توافر وحجوزات القاعات (Rooms Availability) | مركز حل التعارضات الشامل (Global Conflict Resolver) |
| :---: | :---: |
| ![Rooms Availability](assets/screenshots/04-rooms-availability.png)<br/>*جدول إشغال القاعات، الفترات المتاحة، والحجوزات المنفردة والدورية* | ![Global Conflicts](assets/screenshots/05-global-conflicts.png)<br/>*كشف وإدارة التعارضات العابرة للجداول وإعادة الفحص الشامل* |

### المخططات المعمارية وسير العمل
| البنية المعمارية للنظام (Clean Architecture) | دورة التوليد والاعتماد (Generation & Approval Workflow) |
| :---: | :---: |
| ![System Architecture](assets/screenshots/architecture.svg) | ![Workflow Diagram](assets/screenshots/workflow.svg) |

---

## 🗂️ هيكلية المجلدات (Directory Tree)

```text
UniversityTimetablingSystem/
├── UniversityTimetablingSystem.sln                # ملف الحل الرئيسي (.NET 8)
├── UniversityTimetablingSystem.Domain/            # الكيانات الأساسية (Entities) و Enums (بدون تبعيات خارجية)
├── UniversityTimetablingSystem.Application/       # واجهات الخدمات (Interfaces) و DTOs ومصفوفة التشخيص
├── UniversityTimetablingSystem.Infrastructure/    # AppDbContext، الترحيلات (Migrations)، PBKDF2، وتنفيذ الخدمات
├── UniversityTimetablingSystem.SchedulingEngine/  # محرك الجدولة الآلي (Scheduler.cs) وإعادة التوازن
├── UniversityTimetablingSystem.Web/               # واجهة ASP.NET Core MVC، Controllers، Views (AR/EN)، و JS/CSS
├── Database/                                      # سكربتات SQL المساعدة وتوثيق قاعدة البيانات
├── assets/screenshots/                            # البانر، المخططات المعمارية، ولقطات شاشة النظام الحقيقية
├── .github/                                       # قوالب Issues/PRs وخط فحص البناء التلقائي (CI)
├── .env.example                                   # نموذج آمن لمتغيرات البيئة
├── .gitignore                                     # استبعاد ملفات البناء والأسرار والنسخ الاحتياطية
├── CHANGELOG.md                                   # سجل الإصدارات والتغييرات
├── SECURITY.md                                    # سياسة الإبلاغ الآمن عن الثغرات
├── CODE_OF_CONDUCT.md                             # قواعد التعامل والتعليق
├── CONTRIBUTING.md                                # سياسة المساهمة والإصلاحات
└── LICENSE                                        # ترخيص الملكية الحصرية (All Rights Reserved)
```

---

## 🧪 سيناريوهات الاختبار وضمان الجودة (Quality Assurance & Test Scenarios)

يُطبّق النظام مجموعة من قواعد التحقق وضمان الجودة المدمجة مباشرةً داخل محرك الجدولة (`Scheduler.cs`) وخدمات الاعتماد وكشف التعارضات لضمان سلامة الجداول قبل النشر. يوضّح الجدول التالي أبرز سيناريوهات التحقق الفعلية المطبّقة في النظام (بينما يُخطط لإضافة اختبارات وحدة وتكامل آلية `xUnit` في إصدار `v1.1.0` ضمن خارطة الطريق):

| السيناريو (Scenario) | نوع الفحص (Type) | السلوك المتوقع (Expected Behavior) | الحالة (Status) |
| :--- | :---: | :--- | :---: |
| **منع تضارب القاعات (داخلياً وعبر الجداول)**<br/>*Room Double-Booking & Cross-Timetable Prevention* | قيد جدولة<br/>`Scheduling Constraint` | يمنع حجز نفس القاعة في نفس اليوم والفترة الزمنية داخل الجدول أو عبر الجداول النشطة (`GloballyReservedRoomSlots`)، ويستبعد القاعات خارج الخدمة (`OutOfService`). | ✅ مطبّق ومفعّل<br/>`Enforced` |
| **منع تضارب المحاضرين وفحص التفرغ**<br/>*Instructor Overlap & Availability Enforcement* | قيد جدولة<br/>`Scheduling Constraint` | يمنع إسناد محاضر لأكثر من حصة في نفس التوقيت، ويستبعد المحاضرين غير النشطين، ويتحقق من جدول التفرغ (`InstructorAvailability`) وفصل النظري عن العملي. | ✅ مطبّق ومفعّل<br/>`Enforced` |
| **التحقق من سعة القاعة وتقسيم المعامل**<br/>*Room Capacity & Lab Subgroup Splitting* | سعة وموارد<br/>`Capacity & Resources` | يتحقق من توافق نوع القاعة والتجهيزات (جهاز عرض / حواسيب) وسعتها مقارنةً بعدد طلاب الشعبة أو المجموعة الفرعية (`StudentCount`) مع دعم التقسيم التلقائي للمعامل. | ✅ مطبّق ومفعّل<br/>`Enforced` |
| **منع تضارب الشعب والحد اليومي للساعات**<br/>*Group Conflict & Daily Hour Cap* | سلامة الجدولة<br/>`Scheduling Integrity` | يمنع تداخل حصص الشعبة الرئيسية أو مجموعاتها الفرعية (`Sequence`)، ويفرض الحد الأقصى للساعات اليومية (`MaxHoursPerGroupPerDay`) والنوافذ المتتالية للمواد النظرية (3 ساعات). | ✅ مطبّق ومفعّل<br/>`Enforced` |
| **كشف التعارضات وتتبع سلامة الجدول**<br/>*Conflict Detection & Health Tracking* | تكامل البيانات<br/>`Integrity Gate` | يرصد `TimetableHealthTrackingInterceptor` أي تعديل تلقائياً، ويمنع إرسال الجدول للاعتماد عند وجود تعارضات حرجة معلّقة (`Critical / Pending`) أو حصص غير مجدولة. | ✅ مطبّق ومفعّل<br/>`Enforced` |
| **مسار الاعتماد الإداري متعدد المراحل**<br/>*3-Stage Scoped Approval Workflow* | حوكمة ومسار عمل<br/>`Workflow & RBAC` | يفرض التسلسل الإلزامي (`رئيس القسم ← مسؤول الجودة ← عميد الكلية`) مقيداً بنطاق الكلية والقسم (`CollegeId` / `DepartmentId`) مع قفل الجداول المعتمدة والمنشورة. | ✅ مطبّق ومفعّل<br/>`Enforced` |
| **حوكمة الصلاحيات والأمان**<br/>*RBAC, CSRF & XSS Protection* | أمان<br/>`Security Validation` | يتحقق من نشاط المستخدم (`IsActive`) وصلاحياته التفصيلية (`IPermissionService`)، ويحمي نقاط التعديل بـ `Anti-Forgery Tokens` وتشفير `PBKDF2-SHA256` وترميم مخرجات العرض ضد XSS. | ✅ مطبّق ومفعّل<br/>`Enforced` |
| **سلامة الواجهة ثنائية اللغة (RTL / LTR)**<br/>*Bilingual UI & Layout Integrity* | واجهة وتوطين<br/>`UI / Localization` | يدعم التبديل الكامل بين العربية (`RTL`) والإنجليزية (`LTR`) عبر `RequestLocalizationOptions` مع واجهات Bootstrap 5 وVanilla JS خالصة. | ✅ مطبّق ومفعّل<br/>`Enforced` |

---

## 🗺️ خارطة الطريق المستقبلية (Roadmap)

- [x] **v1.0.0** — إطلاق النسخة المؤسسية الكاملة (Clean Architecture، محرك الجدولة ثلاثي المراحل، تقسيم المعامل، دورة الاعتماد، الأمان المتقدم PBKDF2/RBAC/CSRF/XSS، وخط CI).
- [ ] **v1.1.0** — إضافة اختبارات وحدة وتكامل آلية (`xUnit`) لمحرك الجدولة وخدمات الاعتماد وتغطية الكود في CI.
- [ ] **v1.2.0** — تصدير الجداول بصيغة **iCalendar (`.ics`)** و**Excel (`.xlsx`)** مع بوابة عرض مخصصة للطلاب.
- [ ] **v1.3.0** — محرك تحسين متقدم (Metaheuristic / Genetic & Simulated Annealing Optimizer) لتقليل الفجوات الزمنية للطلاب والمدرسين.
- [ ] **v2.0.0** — واجهة API موثقة بـ OpenAPI/Swagger للتكامل المباشر مع أنظمة القبول والتسجيل الجامعية (SIS).

> 💬 لديك فكرة أو ملاحظة حول خارطة الطريق؟ شاركنا رأيك عبر [فتح ملاحظة في Issues](../../issues/new?template=feedback_and_comments.md).

---

## ⚙️ المتطلبات والإعداد العام (Requirements & Configuration)

- **المنصة:** .NET 8 SDK و SQL Server.
- **الإعدادات الآمنة:** يعتمد النظام على متغيرات البيئة (Environment Variables) لتمرير سلسلة الاتصال وكلمة مرور المدير الأولية دون حفظ أي أسرار داخل الكود — راجع ملف [`.env.example`](.env.example).
- **التحقق التلقائي:** يتم فحص بناء كامل الحل تلقائياً عبر GitHub Actions (`.github/workflows/ci-build.yml`) في وضع `Release`.

---

## 🌐 English Summary (Global Overview)

**University Timetabling System (UTS)** is an enterprise-grade, bilingual (**Arabic RTL / English LTR**) academic scheduling platform built with **ASP.NET Core 8 MVC**, **Entity Framework Core 8**, **SQL Server**, and **Clean Architecture**.

- **3-Pass Constraint-Aware Scheduling Engine** with protected 3-hour consecutive theory windows, automatic lab subgroup splitting, daily hour caps, and rebalancing diagnostics.
- **Cross-Timetable Conflict Resolver** with automatic EF Core health tracking.
- **3-Stage Scoped Approval Workflow** (`Head of Department → Quality Officer → Dean of Faculty`) with full revision audit trails.
- **Security Hardened**: PBKDF2-SHA256 password hashing (`FixedTimeEquals`), granular RBAC + per-user overrides, CSRF tokens, and XSS output encoding.

---

## ⚠️ حقوق الملكية وسياسة الاستخدام (Notice)

> © 2026 **University Timetabling System (UTS)** — **All Rights Reserved**.
> يُحظر تماماً نسخ أو استخدام أو إعادة توزيع هذا النظام أو أي جزء من كوده أو تصميمه دون إذن كتابي مسبق من المالك. هذا المستودع متاح **للاطلاع والتعليق والإبلاغ عن الأخطاء وتقديم إصلاحات لهذا المستودع فقط**. راجع [`LICENSE`](LICENSE).
