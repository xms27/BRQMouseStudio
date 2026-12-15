# BRQ Mouse Studio

مشروع تجريبي مكوّن من تطبيق Windows أصلي مستقل وموقع معلومات وتنزيل منفصل. التطبيق يستخدم واجهات Windows لإرسال عمليات الماوس، ولا يحتاج اتصالًا دائمًا. الدفع والاشتراك معطلان.

- تطبيق Windows Forms/C#: `src/BRQMouseStudio/`
- موقع ويب ثنائي اللغة: `index.html`, `styles.css`, `app.js`, `public/`
- تعليمات بناء EXE والمثبّت: [docs/BUILD.md](docs/BUILD.md)
- تعليمات البناء السحابي من الهاتف: [docs/GITHUB-ACTIONS.md](docs/GITHUB-ACTIONS.md)
- Workflow: `.github/workflows/build.yml`
- سكربت PowerShell للبناء المحلي: `scripts/build-windows.ps1`
- إعداد Inno Setup: `installer/BRQMouseStudio.iss`

المثبّت لا يُولد داخل هذه الحزمة؛ GitHub Actions يبنيه على Windows عند تشغيل الـworkflow ويرفعه كـArtifact. حزمة المصدر ليست المثبّت. لا تغيّر رابط الموقع إلى EXE قبل نجاح البناء واختباره.

قبل التوزيع العام، اختبر المثبّت على Windows 10/11، واستبدل بريد الدعم التجريبي، وأضف توقيعًا رقميًا عند توفره.
