# Q Market (كيو ماركت)

[العربية](#العربية) | [English](#english)

---

## English

Q Market is a supermarket management system built for a Yemeni grocery store. It covers point of sale, inventory, customer ordering (delivery or pickup), and reports. The interface is Arabic and right-to-left.

### Components

| Folder | What it is |
|---|---|
| `sql/` | SQL Server schema and base data (`GroceryDB.sql`, `GroceryDB-Part2.sql`, `GroceryDB-Part3.sql`, `migration-permissions-v5.sql`, then `migration-payments-v6.sql`) |
| `src/QMarket.Api` | Central API: ASP.NET Core 8, SignalR, JWT auth, SQL Server (SQLite for development) |
| `src/QMarket.Desktop` | Windows desktop POS: C# WinForms (.NET 8), works offline with SQLite and syncs later |
| `web/` | Customer website: Next.js 14, Tailwind CSS |
| `mobile/` | Customer mobile app: Flutter |
| `assets/` | Logo and icons |

### Features

- Offline-first POS: invoices are saved locally with a GUID and uploaded when the connection returns.
- Customer orders from the website and the app, with delivery or store pickup. Delivery price uses the Haversine distance times a per-km rate.
- Purchase pricing is permission-gated and is not returned by customer endpoints.
- Audit log of every add, edit and delete.
- Real-time updates over SignalR.
- Passwords hashed with PBKDF2-SHA256.

### Run it

1. Create the database by running the scripts in `sql/` on SQL Server.
2. API: set `ConnectionStrings:DefaultConnection` and `Jwt:Key` in `src/QMarket.Api/appsettings.json` (or use environment variables), then `dotnet run`.
3. Desktop: set the API address in `ApiClient.cs`, then `dotnet run` on Windows.
4. Web: copy `web/.env.example` to `web/.env`, set `NEXT_PUBLIC_API_URL`, then `npm install && npm run dev`.
5. Mobile: set the API address in `mobile/lib/api.dart`, then `flutter run`.

### Security notes

- No secrets are committed. `appsettings.json` holds a placeholder JWT key. The API refuses to start in Production until you set your own `Jwt__Key`.
- Development only: a default admin (`0500000000` / `Admin@123`) and a fixed OTP code `123456` exist. Both are disabled in Production. Set `Seed__Admin__Phone` and `Seed__Admin__Password` for a real admin.
- Copy `.env.example` to `.env` and fill your own values. Never commit `.env`.

### Status

Built and tested on a temporary SQLite database. Not yet tested here: SQL Server in production, the desktop app on a real Windows machine, and Docker images. See `README.ar.md` for the Arabic technical notes and `UPDATES.md` for the latest project changes.

---

## العربية

كيو ماركت نظام لإدارة السوبر ماركت: نقطة بيع، مخزون، طلبات الزبائن (توصيل أو استلام) وتقارير. الواجهة عربية بالكامل من اليمين لليسار.

### المكونات

| المجلد | الوصف |
|---|---|
| `sql/` | قاعدة بيانات SQL Server والبيانات الأساسية |
| `src/QMarket.Api` | الـ API المركزي: ASP.NET Core 8 مع SignalR و JWT |
| `src/QMarket.Desktop` | تطبيق سطح المكتب لنقطة البيع (WinForms) ويعمل بدون إنترنت |
| `web/` | موقع الزبائن (Next.js) |
| `mobile/` | تطبيق الجوال (Flutter) |

### ملاحظات أمنية

- لا توجد أسرار في المستودع. مفتاح JWT في `appsettings.json` قيمة مؤقتة، والـ API يرفض الإقلاع في الإنتاج حتى تضع مفتاحك عبر `Jwt__Key`.
- حساب المدير الافتراضي والكود الثابت 123456 للتطوير فقط، ويُعطَّلان في الإنتاج.
- انسخ `.env.example` إلى `.env` وضع قيمك، ولا ترفع `.env` أبداً.

الشرح التقني الكامل بالعربية في `README.ar.md`.
