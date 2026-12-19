# بناء المثبّت من الهاتف عبر GitHub Actions

يستخدم المشروع GitHub Actions لتشغيل Windows سحابيًا، فلا يحتاج المستخدم إلى كمبيوتر Windows لبناء المثبّت. كل تحديث إلى `main` يبدأ بناء Windows. وفي التشغيل اليدوي من **Actions → Build BRQ Mouse Studio → Run workflow** يُرفع Artifact مؤقت للمراجعة.

عند نجاح التشغيل، يحتوي **Artifacts** على `BRQMouseStudio-Windows-Installer.zip`، ويحتفظ به GitHub لمدة 30 يومًا. فكّه للحصول على `BRQMouseStudio-Setup-0.5.0-win-x64.exe`. هذا Artifact مخصص للبناء والتحقق، وليس رابط تنزيل دائمًا.

إصدار معاينة رسمي ينشأ عند دفع tag اسمه `v*` إلى GitHub: يعيد workflow بناء التطبيق على Windows، ثم يرفق EXE تلقائيًا بإصدار GitHub Pre-release فقط بعد نجاح خطوة البناء. تشغيل workflow اليدوي لا ينشئ Release. الموقع لا يفعّل الرابط المباشر إلا بعد وجود أصل EXE وقراءة حجمه الحقيقي. لا يُعد إصدار 0.4.0 السابق حزمة 0.5.0.

يمكن متابعة البناء على [GitHub Actions](https://github.com/xms27/BRQMouseStudio/actions) وفتح [الإصدارات](https://github.com/xms27/BRQMouseStudio/releases). نجاح workflow يثبت نجاح التجميع فقط؛ لا يثبت تجربة تثبيت وتشغيل فعلية على جهاز Windows.
