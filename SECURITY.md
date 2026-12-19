# سياسة الأمان | Security Policy

## الإصدارات المدعومة | Supported Versions

| Version | Supported |
| ------- | --------- |
| `v1.0.x` | ✅ مدعوم (Supported) |

---

## الإبلاغ عن ثغرة أمنية | Reporting a Vulnerability

نأخذ أمان **نظام الجدولة الجامعية الذكي (UTS)** على محمل الجد. إذا اكتشفت ثغرة أمنية في هذا المستودع (مثل ثغرة في الصلاحيات، المصادقة، XSS، CSRF، أو حقن SQL):

1. **لا تنشر تفاصيل الثغرة علناً** في قسم Issues العام.
2. استخدم ميزة **GitHub Private Vulnerability Reporting** (من تبويب `Security → Advisories → Report a vulnerability`) أو تواصل مع مالك المستودع بشكل خاص.
3. قم بتضمين:
   - وصف واضح للثغرة والملف/النقطة المتأثرة.
   - خطوات إعادة الإنتاج (Proof of Concept) دون التسبب بأي ضرر.
   - مقترح للإصلاح إن وُجد.

سنقوم بمراجعة البلاغ والرد عليه خلال **72 ساعة** والعمل على إصلاحه وتوثيقه بأسرع وقت.

---

## المعايير الأمنية المطبّقة في النظام | Security Controls Implemented
- تشفير كلمات المرور باستخدام **PBKDF2-SHA256** (100,000 دورة) مع مقارنة ثابتة الزمن (`CryptographicOperations.FixedTimeEquals`).
- نظام صلاحيات دقيق (RBAC + Per-User Overrides) مع التحقق المستمر من حالة نشاط المستخدم (`IsActive`) ونطاق الكلية/القسم.
- حماية جميع إجراءات التعديل بـ **Anti-Forgery Tokens (`[ValidateAntiForgeryToken]`)** ضد هجمات CSRF.
- ترميز مخرجات HTML وJavaScript (`HtmlEncode` / `utsEscapeHtml`) لمنع ثغرات XSS.
- عدم تخزين أي كلمات مرور أو سلاسل اتصال إنتاجية داخل المستودع (استخدام متغيرات البيئة و`.env.example`).
