# بناء المثبّت من الهاتف عبر GitHub Actions

يتكفل GitHub Actions بتشغيل بيئة Windows سحابية. لا يحتاج رفع الشفرة أو استخدام PowerShell من الآيفون بعد إعداد المستودع.

بعد أن يظهر المستودع الخاص `BRQMouseStudio` في حسابك، افتح تبويب **Actions**، واختر **Build BRQ Mouse Studio**، ثم اضغط **Run workflow**. عند اكتمال المهمة بنجاح، افتح نتيجة التشغيل، وانتقل إلى **Artifacts**، ونزّل `BRQMouseStudio-Windows-Installer.zip` إلى الهاتف. فك ملف Artifact المضغوط لتحصل على `BRQMouseStudio-Setup-0.1.0-win-x64.exe`.

سير البناء موجود في `.github/workflows/build.yml`. يشتغل تلقائيًا عند تعديل ZIP الجذر أو ملف الـworkflow، ويمكن تشغيله يدويًا من Actions. يحفظ GitHub الـArtifact لمدة 30 يومًا حسب إعداد Workflow الحالي. نتائج البناء لا تنشئ إصدار Release عامًا، ولا تُنشر على موقع التنزيل تلقائيًا.

بعد اختبار المثبّت على جهاز Windows، انشره في الموقع بشكل منفصل في `downloads/` وحدّث زر التنزيل من حزمة المصدر إلى الملف النهائي. لا يوجه الموقع إلى ملف EXE إلا بعد نجاح أول تشغيل للبناء ومراجعة Artifact.
