# بناء المثبّت من الهاتف عبر GitHub Actions

يستخدم المشروع GitHub Actions لتشغيل Windows سحابيًا، فلا يحتاج المستخدم إلى كمبيوتر Windows لبناء المثبّت. التحديثات تُدفع إلى مستودع BRQ المرتبط، ويعمل المسار تلقائيًا عند تغيير `BRQMouseStudio-Source.zip` أو ملف workflow. يمكن أيضًا فتح تبويب **Actions** ثم **Build BRQ Mouse Studio** ثم **Run workflow**.

عند نجاح التشغيل، يحتوي **Artifacts** على `BRQMouseStudio-Windows-Installer.zip`، وهو ملف مؤقت يحتفظ به GitHub لمدة 30 يومًا. فكّه للحصول على `BRQMouseStudio-Setup-0.5.0-win-x64.exe`. هذا Artifact مخصص للبناء والتحقق، وليس رابط تنزيل دائمًا.

بعد نجاح CI، يُرفع المثبّت إلى GitHub Release باسم `v0.5.0` حتى يصبح له رابط مباشر دائم ويُستخدم في الموقع. لا يظهر الإصدار النهائي أو يتغير رابط الموقع قبل التأكد من وجود أصل EXE وقياس حجمه. إصدار 0.4.0 السابق ليس حزمة 0.5.0.

يمكن متابعة البناء على [GitHub Actions](https://github.com/xms27/BRQMouseStudio/actions) وفتح [الإصدارات](https://github.com/xms27/BRQMouseStudio/releases). نجاح workflow يثبت نجاح التجميع فقط؛ لا يثبت تجربة تثبيت وتشغيل عملية على جهاز Windows.
