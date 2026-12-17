# BRQMouse License Server

خدمة Node.js 20+ مستقلة تعتمد MySQL عبر `DATABASE_URL`. الاختبارات تستخدم mocks ومفاتيح مؤقتة؛ لا تتصل بقاعدة بيانات الإنتاج.

## الإعداد

وفّر `DATABASE_URL` و`BRQ_LICENSE_ADMIN_EMAIL` و`MANUS_PROJECT_ID` و`MANUS_OAUTH_PORTAL_URL` و`MANUS_OAUTH_API_URL` و`MANUS_JWT_SECRET` من بيئة التشغيل/منصة Manus. لا يلزم إعداد issuer أو JWKS أو client secret أو أسرار جلسة/تشفير خاصة بالخدمة. يجب أن يكون عنوان البريد الإداري مطابقًا تمامًا للبريد الذي يعيده Manus `GetUserInfo`. OAuth callback ثابت: `https://brqmouse-ec7vgpt6.manus.space/api/auth/callback`.

عند التشغيل، تطبق الخدمة migrations ثم تنشئ زوج ES256 P-256 عند غياب مفتاح، وتحفظ PKCS8 مشفرًا فقط بـ AES-256-GCM في MySQL. مفتاح التشفير مشتق عبر HKDF-SHA256 من `MANUS_JWT_SECRET` و`MANUS_PROJECT_ID`. التهيئة تستخدم insert-if-absent ثم تقرأ الفائز، لتقليل سباق أول تشغيل بين النسخ. لا يُخزّن private key مكشوفًا. احتفظ بسر المنصة ثابتًا؛ تغييره يجعل المفتاح المخزن غير قابل لفك التشفير.

شغّل `npm start` خلف proxy/TLS موثوق. يطبّق بدء التشغيل migrations تلقائيًا؛ `npm run migrate` متاح للتشغيل المقصود على قاعدة البيانات المهيأة.

## API

- `GET /api/license/public-key` → `{publicKey, algorithm:"ES256", graceHours:72}`.
- `POST /api/license/activate` مع `{code,deviceHash}` → عند النجاح `{ok:true,token,publicKey,expiresAt}`.
- `POST /api/license/verify` مع `{token,deviceHash}` يتحقق من ES256 وربط الجهاز والحالة، ويعيد token مجددًا مع publicKey.

الترخيص يقبل جهازًا واحدًا: إعادة تفعيل الجهاز نفسه مقبولة، والجهاز المختلف مرفوض حتى إعادة ضبط الترخيص من الإدارة. JWT متوافق مع عميل ES256 الحالي (`iss=brqmouse-license`, `aud=brqmouse-client`, `lid`, `deviceHash`)، ومدته الافتراضية 30 يومًا قابلة للضبط عبر `LICENSE_TOKEN_DAYS`. العميل يستورد public JWK. حد المعدل على واجهات الترخيص مشترك بين النسخ ومخزن في MySQL؛ تُستخدم تجزئة IP بدل العنوان المكشوف.

## لوحة الإدارة

ابدأ OAuth من `GET /api/auth/login`. يمر التفويض إلى Manus `app-auth`؛ يتم تبادل authorization_code ثم استدعاء `GetUserInfo` باستخدام accessToken، ويُقبل فقط البريد المطابق لـ`BRQ_LICENSE_ADMIN_EMAIL`. state وnonce مربوطان بcookie قصيرة العمر single-use. الجلسة موقعة بـHMAC مشتق من `MANUS_JWT_SECRET`، والكوكي `HttpOnly; Secure; SameSite=None`. استخدم `GET /admin/api/session` لجلب CSRF token عشوائي مستقل، ثم أرسله في `X-CSRF-Token` لكل تغيير. مسار الخروج `POST /admin/api/logout`، كما يوجد `POST /api/auth/logout`.

- `POST /admin/api/licenses/batch` `{count:1..500}` ينشئ ويعرض الأكواد مرة واحدة.
- `GET /admin/api/licenses`, `GET /admin/api/licenses.csv`
- `PATCH /admin/api/licenses/:id/disable` أو `/enable`; `POST /admin/api/licenses/:id/reset` لمسح ربط الجهاز.

## تحقق محلي

`npm test` لا يتصل بقاعدة الإنتاج، ولا ينشئ أكوادًا حقيقية؛ يستخدم قاعدة mock ومفاتيح اختبار مؤقتة.
