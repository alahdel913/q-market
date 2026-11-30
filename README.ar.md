# نظام إدارة سوبر ماركت - كيو ماركت Q Market (الجزء الأول)

الهوية البصرية: أخضر غامق فخم + ذهبي + أبيض، خط عربي حديث (Cairo)، اتجاه RTL بالكامل.

## مكونات المشروع

| المجلد | الوصف |
|---|---|
| `sql/GroceryDB.sql` | قاعدة البيانات الرئيسية على SQL Server (كل الجداول والعلاقات والفهارس والبيانات الأساسية) |
| `src/QMarket.Api` | الـ API المركزي: ASP.NET Core 8 + SignalR + JWT + SQL Server |
| `src/QMarket.Desktop` | تطبيق سطح المكتب: C# WinForms (.NET 8) مع دعم العمل بدون إنترنت عبر SQLite |

## 1. تجهيز قاعدة البيانات (SQL Server)

نفّذ السكربت في SQL Server Management Studio أو Azure Data Studio:

```
sql/GroceryDB.sql
```

ينشئ قاعدة `GroceryDB` بكل الجداول (27 جدولاً) مع الفهارس والعلاقات، ويزرع:
- الأدوار: مدير Admin، كاشير Cashier، موصل Delivery، زبون Customer
- حساب المدير الافتراضي: الجوال `0500000000` / كلمة المرور `Admin@123` (غيّرها فور أول دخول)
- إعدادات افتراضية: سعر كيلو التوصيل 150 ريال، ضريبة 15%
- العميل النقدي الافتراضي لنقطة البيع

## 2. تشغيل الـ API

```
cd src/QMarket.Api
```

عدّل `appsettings.json`:

- `ConnectionStrings:DefaultConnection` — الافتراضي:
  `Server=localhost;Database=GroceryDB;Trusted_Connection=True;TrustServerCertificate=True`
  لـ SQL Server بمستخدم وكلمة مرور:
  `Server=localhost;Database=GroceryDB;User Id=sa;Password=****;TrustServerCertificate=True`
- `Jwt:Key` — مفتاح التوقيع السري (غيّره في الإنتاج)
- `Otp:TestMode` — `true` يعني كود التحقق الثابت `123456`. للإنتاج: اربط Firebase Phone Auth من جهة العميل واستبدل التحقق في `Services/OtpService.cs`

ثم:

```
dotnet run
```

الـ API يعمل على `http://localhost:5000` افتراضياً. نقطة SignalR: `/hubs/notifications`.

## 3. تشغيل تطبيق سطح المكتب

على جهاز ويندوز مع .NET 8 SDK:

```
cd src/QMarket.Desktop
```

افتح `ApiClient.cs` وحدّث `BaseUrl` بعنوان الـ API (الافتراضي `http://localhost:5000/`)، ثم:

```
dotnet run
```

أو افتح الحل كاملاً `QMarket.sln` في Visual Studio 2022 وشغّل المشروعين معاً.

## ملاحظات معمارية مهمة

- **الـ API هو الوسيط الوحيد**: سطح المكتب لا يتصل بقاعدة البيانات مباشرة.
- **سعر الشراء سري**: يظهر في تطبيق سطح المكتب فقط. نقاط نهاية الزبون (`api/products/public`, المفضلة, العروض) ترجع نماذج DTO لا تحتوي سعر الشراء إطلاقاً.
- **العمل بدون إنترنت (Offline-First POS)**: عند انقطاع الاتصال تحفظ الفاتورة محلياً في SQLite مع معرّف فريد GUID، وخدمة خلفية ترفعها للـ API كل 15 ثانية فور عودة الاتصال. القيد الفريد على `Sales.InvoiceGuid` يمنع أي تكرار حتى لو أُرسلت الفاتورة مرتين.
- **حساب التوصيل**: معادلة Haversine بين إحداثيات السوبر (تضبطها في شاشة الإعدادات، خذها من OpenStreetMap) وإحداثيات العميل × سعر الكيلو. بدون أي مفاتيح مدفوعة.
- **سجل العمليات**: كل إضافة/تعديل/حذف يسجل تلقائياً في جدول `AuditLog` مع اسم المستخدم.
- **SignalR**: الأحداث المبثوثة فورياً: `OrderCreated`, `OrderStatusChanged`, `OfferChanged`, `SettingsChanged`, `NotificationReceived`.
- **كلمات المرور**: مجزأة بـ PBKDF2-SHA256 (100 ألف تكرار) — لا تُحفظ نصاً واضحاً أبداً.

## بيانات الدخول الافتراضية (بيئة التطوير فقط)

| الدور | الجوال | كلمة المرور |
|---|---|---|
| مدير (تطوير فقط) | 0500000000 | Admin@123 |
| زبون (OTP، تطوير فقط) | أي رقم | الكود الثابت في وضع الاختبار: 123456 |

هذه البيانات تعمل فقط عند التشغيل ببيئة Development. في الإنتاج تُعطَّل تلقائياً (انظر فحوصات الإصدار أدناه).

## العملة

العملة الافتراضية **الريال اليمني** ومسماها "ريال" قابل للتغيير من إعدادات المتجر (`Settings.CurrencyLabel` عبر `PUT /api/settings`)، وتقرأه الواجهات (الموقع والتطبيق) تلقائياً من `GET /api/settings`. سعر التوصيل الافتراضي 150 ريال يمني لكل كيلومتر.

## فحوصات الإصدار (Release Checks)

الـ API يفرض هذه الفحوصات عند بدء التشغيل ببيئة Production ويرفض الإقلاع إن لم تتحقق:

1. **تعطيل وضع اختبار OTP**: الكود الثابت 123456 يعمل فقط في Development (مضبوط في `appsettings.Development.json`). ملف `appsettings.json` قيمته `Otp:TestMode=false`. ولو فعّلت TestMode في الإنتاج بالخطأ يتوقف التشغيل برسالة خطأ واضحة. في الإنتاج تولَّد أكواد عشوائية، والتسليم للعميل عبر Firebase Phone Auth من جهة العميل.
2. **سر JWT فريد**: يجب تعيين `Jwt__Key` كمتغير بيئة؛ القيمة الافتراضية في الملفات تُرفض في الإنتاج ويتوقف التشغيل.
3. **لا مدير افتراضي في الإنتاج**: حساب 0500000000/Admin@123 يُزرع فقط في Development. في الإنتاج عيّن `Seed__Admin__Phone` و `Seed__Admin__Password` كمتغيرات بيئة لإنشاء المدير الأول الفريد؛ بدونهما لا يُنشأ أي مدير وتظهر رسالة تحذير في السجل.

مثال التشغيل في الإنتاج:
```
export ASPNETCORE_ENVIRONMENT=Production
export Jwt__Key="سر-فريد-طويل-عشوائي"
export Seed__Admin__Phone="05xxxxxxxx"
export Seed__Admin__Password="كلمة-سر-قوية"
dotnet QMarket.Api.dll
```

## نتائج التحقق: ما اجتاز هنا وما يحتاج بيئتك

**اجتاز فعلياً هنا (على قاعدة SQLite مؤقتة، .NET 8):**
- بناء الحل كاملاً بصفر أخطاء.
- تسجيل دخول المدير، إنشاء/مزامنة الفواتير (idempotent بالـ GUID)، التقارير، الديون، المرتجعات، حساب التوصيل بـ Haversine.
- الجزء الثاني: طلب ضيف من الموقع (إنشاء زبون تلقائياً بالجوال)، الاستلام من المحل بتوصيل 0، إعادة الطلب، تقييم الطلب بعد التوصيل (ورفض التقييم المكرر 409)، كشف حساب الزبون `me/statement` وطلباته `me/orders`، الإشعار التلقائي للزبائن عند إضافة عرض، مستويات تنبيه الانتهاء (عاجل/قريب/تنبيه مبكر).
- فحوصات الإصدار الثلاثة أعلاه: التشغيل في الإنتاج بدون أسرار يفشل برسالة واضحة؛ المدير الافتراضي وكود 123456 مرفوضان في الإنتاج؛ المدير الفريد من متغيرات البيئة يعمل.
- توثيق Swagger يعمل على `/swagger`.

**لم يُختبر هنا ويحتاج بيئتك (SQL Server / Windows):**
- تنفيذ `sql/GroceryDB.sql` ثم `sql/GroceryDB-Part2.sql` على SQL Server حقيقي، وتشغيل الـ API عليه بمزود SqlServer.
- تشغيل تطبيق سطح المكتب (WinForms) على ويندوز وبناء ملف exe.
- بث SignalR مع عملاء حقيقيين متزامنين.
- نشر Docker (`docker compose up`) على خادمك: الأوصاف جاهزة في `Dockerfile` و `docker-compose.yml` ولم تُبنَ الصور هنا.
- نشر الموقع على Vercel وبناء تطبيق Flutter (APK): يحتاج حساباتك وأدوات البناء.

## حدود الاختبار في التسليم

- بُني المشروعان بصفر أخطاء وصفر تحذيرات على .NET 8.
- جرى اختبار تشغيل فعلي للـ API (تسجيل دخول، فواتير، مزامنة، تقارير، ديون، مرتجعات، توصيل) على قاعدة SQLite مؤقتة؛ لم يُختبر على SQL Server حقيقي (نفّذ السكربت عندك ثم شغّل الـ API).
- واجهات ويندوز بُنيت برمجياً بدون أخطاء ترجمة لكنها لا تُشغَّل إلا على ويندوز؛ أي خطأ يظهر عند التشغيل أرسله لي وأصلحه فوراً.

## الجزء الثاني: الموقع والتطبيق والنشر

### الموقع (web/) — Next.js 14
```
cd web
npm install
echo "NEXT_PUBLIC_API_URL=http://localhost:5111" > .env.local
npm run dev        # تطوير على :3000
npm run build && npm start   # إنتاج
```
النشر على Vercel (خطوة بخطوة):

1. ثبّت أداة Vercel: `npm install --global vercel@latest`
2. سجّل الدخول: `vercel login` (يفتح رابط موافقة في المتصفح — سجّل بحسابك واضغط Approve)
3. انشر من مجلد الموقع: `cd web && vercel deploy --prod --yes`
4. اضبط عنوان الـ API المباشر: `vercel env add NEXT_PUBLIC_API_URL production` ثم أدخل عنوان الـ API، وأعد النشر بنفس الأمر في الخطوة 3.

ملف `web/vercel.json` جاهز (إطار Next.js مضبوط مسبقًا). ملاحظة: الموقع لن يعرض منتجات حقيقية حتى يُستضاف الـ API في مكان ما ويُضبط `NEXT_PUBLIC_API_URL` على عنوانه.

### التطبيق (mobile/) — Flutter
```
cd mobile
flutter pub get
flutter run                      # تطوير
flutter build apk --release      # ينتج build/app/outputs/flutter-apk/app-release.apk
```
- ملف APK الجاهز (Android، release): `dist/app-release.apk`
- ملف exe لسطح المكتب (Windows 64-bit، مستقل لا يحتاج .NET): `dist/desktop/QMarket.Desktop.exe`
- عنوان الخادم يُعدَّل من شاشة الدخول في التطبيق (الافتراضي `http://10.0.2.2:5111` لمحاكي أندرويد).

### النشر بالحاويات (API + SQL Server)
```
cp .env.example .env   # املأ القيم: كلمة سر القاعدة، سر JWT، جوال المدير وكلمة سره
docker compose up -d --build
```
بعد أول تشغيل نفّذ سكربت القاعدة داخل الحاوية أو من جهازك: `sql/GroceryDB.sql` ثم `sql/GroceryDB-Part2.sql`.

### توثيق API التفاعلي
بعد تشغيل الـ API: افتح `/swagger` (مثلاً http://localhost:5111/swagger) — يشمل كل نقاط النهاية مع دعم توكن Bearer.
