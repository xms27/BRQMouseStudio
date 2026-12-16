# بناء BRQ Mouse Studio على Windows

المشروع يوفّر تطبيقًا ذاتي الاحتواء لمنصة Windows x64، ثم يُغلّف `BRQMouseStudio.exe` داخل مثبّت Windows واحد بصيغة EXE. ملف EXE المستقل وملف Setup يخرجان عند تنفيذ خطوات هذا الدليل على Windows؛ الملفات الموجودة في المشروع حاليًا هي المصدر والسكربتات.

## المتطلبات

- كمبيوتر يعمل بـ Windows 10 أو Windows 11 بمعمارية x64.
- .NET 8 SDK لويندوز x64. يلزم SDK للبناء، وليس مجرد .NET Runtime.
- Inno Setup 7 أو 6 لإنشاء ملف التثبيت.

نزّل .NET 8 SDK من [صفحة تنزيل .NET الرسمية](https://dotnet.microsoft.com/download/dotnet/8.0)، وثبّت Inno Setup من [موقع المشروع الرسمي](https://jrsoftware.org/isdl.php). إن كنت تستخدم البرنامج تجاريًا، اقرأ ترخيص Inno Setup وشروطه الحالية لدى ناشريه.

## إنشاء EXE والمثبّت

1. فكّ حزمة المصدر إلى مجلد على Windows.
2. ثبّت .NET 8 SDK وInno Setup.
3. افتح PowerShell داخل المجلد الرئيسي للمشروع.
4. نفّذ:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\build-windows.ps1
```

السكربت يشغّل `dotnet publish` بوضع `win-x64` و`SelfContained=true` و`PublishSingleFile=true`، ثم ينفّذ مترجم Inno Setup `ISCC.exe` على `installer/BRQMouseStudio.iss`.

## الملفات الناتجة

- التطبيق المستقل: `src/BRQMouseStudio/bin/Release/net8.0-windows/win-x64/publish/BRQMouseStudio.exe`
- مثبّت التوزيع: `artifacts/installer/BRQMouseStudio-Setup-0.2.0-win-x64.exe`

حزمة .NET ذاتية الاحتواء تتضمن runtime الخاص بها؛ حجمها أكبر من تطبيق يعتمد على runtime مثبت مسبقًا. توثيق Microsoft يوضح أن نشر single-file خاص بنظام التشغيل والمعمارية، لذا استهدفنا Windows x64 صراحةً [1].

## الإصدار 0.2.0 الجاري

يضيف هذا التحديث واجهة لوحة مفاتيح أولية إلى وظائف الماوس الموجودة. Screen Actions وMacro Recorder والتحكم Pause/Resume والحفظ المحلي واختبارات التشغيل الفعلية لا تعتبر مكتملة في هذه المرحلة.

## الاختبار قبل التوزيع

شغّل التطبيق على Windows 10 أو Windows 11، وجرّب كل إجراء في تطبيق عادي. ابدأ بفاصل 1000 ms وعدد قليل من العمليات. اختبر زر Stop وF6، وجرّب إغلاق التطبيق أثناء التشغيل. نظام Windows قد يرفض الإدخال في بعض التطبيقات أو عند اختلاف مستوى الصلاحية؛ لا يستخدم هذا المشروع تجاوزًا لذلك الرفض.

لا توزع نسخة عامة قبل اختبارها، وتوقيعها رقميًا من ناشر موثوق، واستبدال بريد الدعم التجريبي في الموقع. ملف MSI غير متضمن؛ المثبّت الناتج هنا EXE.

## رفع الحزمة لموقع التنزيل

بعد البناء، أنشئ مجلد `downloads` في جذر الموقع وانسخ إليه ملف المثبّت الناتج، ثم غيّر رابط التنزيل في `index.html` من حزمة المصدر إلى `BRQMouseStudio-Setup-0.2.0-win-x64.exe`. لا تفعل ذلك قبل التأكد من وجود الملف واختباره. في نسخة المصدر الحالية، زر التنزيل يحمّل ملف المصدر ويصرّح بأنه ليس مثبّتًا.

## مراجع البناء

يعرض مرجع Microsoft خصائص النشر الذاتي بملف واحد، وأمر `dotnet publish -r win-x64` [1]. يعرّف Inno Setup نفسه كأداة مفتوحة المصدر لبناء مثبتات Windows ويدعم إخراج مثبت EXE مفرد [2].

[1]: https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview "Create a single file for application deployment - .NET"
[2]: https://jrsoftware.org/isinfo.php "Inno Setup"
