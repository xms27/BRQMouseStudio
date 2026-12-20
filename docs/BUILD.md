# بناء BRQ Mouse Studio على Windows

يستهدف التطبيق Windows 10/11 x64 ويُبنى بـ.NET 8 كبرنامج ذاتي الاحتواء. يغلّف Inno Setup التطبيق في ملف تثبيت EXE واحد. المصدر في هذا المستودع هو مشروع BRQ القائم؛ لا يحتاج إلى مشروع جديد.

## متطلبات البناء المحلي

- Windows 10 أو Windows 11 x64.
- .NET 8 SDK، لا Runtime فقط.
- Inno Setup 7 أو 6.

نزّل [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) و[Inno Setup](https://jrsoftware.org/isdl.php) من الموقع الرسمي لكل منهما، وراجع شروط ترخيص Inno Setup إذا كنت ستوزّع البرنامج تجاريًا.

## بناء التطبيق والمثبّت

من PowerShell في جذر المشروع:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\build-windows.ps1
```

يشغّل السكربت `dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true`، ثم مترجم Inno Setup. المسارات المتوقعة:

- التطبيق: `src/BRQMouseStudio/bin/Release/net8.0-windows/win-x64/publish/BRQMouseStudio.exe`
- المثبّت: `artifacts/installer/BRQMouseStudio-Setup-0.6.0-win-x64.exe`

## البناء السحابي

يُشغّل GitHub Actions على Windows عند تحديث `BRQMouseStudio-Source.zip` أو سير البناء، أو يدويًا من تبويب Actions. يرفع Artifact مؤقتًا لمدة 30 يومًا. Artifact ليس إصدارًا عامًا ولا رابط الموقع المباشر؛ يُنشأ Artifact على البناء اليدوي أو تحديث `main`. لا يُنشأ إصدار GitHub جديد إلا عند دفع وسم إصدار؛ الوسوم `v*` تُنشر كإصدارات تجريبية غير مستقرة عبر سير العمل الحالي. الإصدار المستقر السابق `v0.5.0` لا يُستبدل.

## حالة إصدار الواجهة 0.6.0

يتضمن 0.6.0 إعادة تصميم الواجهة الرئيسية. الأقسام العاملة مرتبطة بالأدوات الموجودة فقط؛ مراقبة الشاشة والماكرو الذكي والإعدادات و«حول» تظهر «قريبًا» ومعطّلة. زر الترخيص يفتح نموذج التفعيل الموجود. نجاح البناء الآلي لا يعني أن الإصدار اختُبر يدويًا على Windows أو أصبح Stable.

## التحقق والسلامة

بعد تثبيت النسخة على Windows، اختبرها أولًا في تطبيق عادي وبعدد قليل وفاصل 1000 ms. تحقق من الأنواع الخمسة للماوس، ومفتاح F6 وStop، والإغلاق، واللغة، وMini Mode، وScreen Points والماكرو بحذر. لا تسجل كلمات مرور أو محتوى حساس. قد يمنع Windows إدخالًا في تطبيقات معينة؛ المشروع لا يتجاوز ذلك.

لا يمكن لـCI أو فحوص الموقع إثبات التشغيل العملي لـ`SendInput` أو التسجيل العام أو اختلافات الشاشات وDPI. لا يُقال إن اختبار Windows اليدوي اكتمل إلا بعد توثيقه فعليًا. نجاح التجميع لا يضمن أن كل أحداث الإدخال ستُعالج بالمعدل المطلوب.

مرجع Microsoft: [نشر تطبيق .NET في ملف واحد](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview). مرجع المثبّت: [Inno Setup](https://jrsoftware.org/isinfo.php).
