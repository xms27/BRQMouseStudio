# BRQMouse License Server

خدمة Node.js 22+ مستقلة تعتمد MySQL عبر `DATABASE_URL`. الاختبارات تستخدم mocks ومفاتيح مؤقتة ولا تتصل بقاعدة بيانات الإنتاج.

## الإعداد والتشغيل

وفّر `DATABASE_URL` و`BRQ_LICENSE_ADMIN_EMAIL` و`MANUS_PROJECT_ID` و`MANUS_OAUTH_PORTAL_URL` و`MANUS_OAUTH_API_URL` و`MANUS_JWT_SECRET` من بيئة التشغيل/منصة Manus. لا يلزم إعداد issuer أو JWKS أو client secret أو أسرار جلسة/تشفير خاصة بالخدمة. يجب أن يطابق البريد الإداري تمامًا البريد الذي يعيده Manus `GetUserInfo`. OAuth callback ثابت: `https://brqmouse-ec7vgpt6.manus.space/api/auth/callback`.

لا يطبق `npm start` الهجرات تلقائيًا. قبل بدء إصدار يعتمد تغييرات المخطط، خذ نسخة احتياطية، اختبر الاستعادة والهجرة على بيئة مطابقة، ثم شغّل `npm run migrate` كخطوة نشر يدوية معتمدة وتحقق من نجاحها. بعد ذلك شغّل `npm start` خلف proxy/TLS موثوق. يمكن تفعيل `RUN_MIGRATIONS=true` عند بدء الخادم فقط إذا كان ذلك مقصودًا صراحة ضمن خطوة نشر مضبوطة؛ لا تضبطه افتراضيًا في التشغيل العادي.

تنشئ الخدمة زوج ES256 P-256 عند غياب مفتاح، وتحفظ PKCS8 مشفرًا فقط بـ AES-256-GCM في MySQL. مفتاح التشفير مشتق عبر HKDF-SHA256 من `MANUS_JWT_SECRET` و`MANUS_PROJECT_ID`. التهيئة تستخدم insert-if-absent ثم تقرأ الفائز لتقليل سباق أول تشغيل بين النسخ. احتفظ بسر المنصة ثابتًا؛ تغييره يجعل المفتاح المخزن غير قابل لفك التشفير.

## رموز الترخيص

- `GET /api/license/public-key` يعيد المفتاح العام وخوارزمية ES256 وفترة سماح 72 ساعة.
- `POST /api/license/activate` و`POST /api/license/verify` هما واجهتا Mouse Studio.
- `POST /api/file-sentinel/license/activate` و`POST /api/file-sentinel/license/verify` هما واجهتا File Sentinel.

الرمز المدفوع الواحد صالح للتطبيقين، وتُصدر الخدمة JWT منفصل الجمهور لكل تطبيق (`brqmouse-client` و`brq-file-sentinel-client`). يبدأ الاشتراك من أول تفعيل في أي تطبيق، وتُفرض مدة 39 يومًا. المقاعد مستقلة لكل تطبيق: Starter جهاز واحد، Pro جهازان، Ultimate ثلاثة أجهزة. FREE TRIAL سبعة أيام وجهاز واحد لـFile Sentinel فقط؛ رفض تفعيله في Mouse Studio مفروض في الخادم. لا يوفر النظام هوية مستخدم أو ضمانًا تقنيًا لمنع إصدار تجربة أخرى للشخص نفسه.

تظل تراخيص Mouse Studio القديمة المدفوعة بجهاز واحد مقبولة. لا تصدر لوحة الإدارة رموز Mouse Studio القديمة الجديدة؛ تظهر سجلاتها للعرض فقط. تستخدم خدمة الترخيص تجزئة IP لمحدد المعدل بدل تخزين عنوان IP مكشوفًا.

## لوحة الإدارة

ابدأ OAuth من `GET /api/auth/login`. يمر التفويض إلى Manus `app-auth`؛ يتم تبادل authorization_code ثم استدعاء `GetUserInfo` باستخدام accessToken، ويُقبل فقط البريد المطابق لـ`BRQ_LICENSE_ADMIN_EMAIL`. state وnonce مربوطان بcookie قصيرة العمر single-use. الجلسة موقعة بـHMAC مشتق من `MANUS_JWT_SECRET`، والكوكي `HttpOnly; Secure; SameSite=None`. استخدم `GET /admin/api/session` لجلب CSRF token عشوائي مستقل، ثم أرسله في `X-CSRF-Token` لكل تغيير. مسار الخروج `POST /admin/api/logout`، كما يوجد `POST /api/auth/logout`.

- `POST /admin/api/licenses/batch` ينشئ دفعة حتى 500 رمز؛ المنتج إما FREE TRIAL لـFile Sentinel أو اشتراك bundle مدفوع. تظهر الرموز مرة واحدة فقط.
- `GET /admin/api/licenses` و`GET /admin/api/licenses.csv` يعرضان سجلات المنتج المحدد دون كشف الرموز.
- `PATCH /admin/api/licenses/:id/disable` أو `/enable` و`POST /admin/api/licenses/:id/reset` لإدارة الترخيص المستقل القديم أو التجريبي.
- `PATCH /admin/api/subscriptions/:id/disable` أو `/enable` و`POST /admin/api/subscriptions/:id/reset` لإدارة الاشتراك المشترك ومسح مقاعد الجهاز للتطبيقين دون تمديد مدة الاشتراك.

## الاختبارات

من مجلد `server`:

```bash
npm ci
npm test
```

الاختبارات لا تتصل بقاعدة بيانات الإنتاج ولا تنشئ رموزًا حقيقية؛ تستخدم قاعدة mock ومفاتيح اختبار مؤقتة.
