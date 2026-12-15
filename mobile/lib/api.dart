import 'dart:typed_data';
import 'dart:convert';
import 'dart:math';
import 'package:http/http.dart' as http;
import 'package:shared_preferences/shared_preferences.dart';

/// عميل الـ API المركزي — التطبيق لا يتصل بقاعدة البيانات إطلاقاً
class Api {
  static String baseUrl = "https://qmarket-api.runasp.net"; // الـ API المباشر (افتراضي)
  static String? token;
  static String? fullName;
  static String? role;
  static int? customerId;
  static String currencyLabel = "ريال"; // الريال اليمني افتراضياً، ويُحدَّث من إعدادات المتجر

  static Future<void> load() async {
    final p = await SharedPreferences.getInstance();
    permissions = (p.getStringList("permissions") ?? const []).toSet();
    // عنوان الـ API ثابت على الخادم المباشر — لا يُقرأ أي عنوان محفوظ
    token = p.getString("token");
    fullName = p.getString("fullName");
    role = p.getString("role");
    customerId = p.getInt("customerId");
  }

  static Set<String> permissions = {};

  static Future<void> saveSession(String t, String name, String r, int? cid, [List<dynamic>? perms]) async {
    final p = await SharedPreferences.getInstance();
    token = t; fullName = name; role = r; customerId = cid;
    permissions = (perms ?? const []).whereType<String>().toSet();
    await p.setString("token", t);
    await p.setString("fullName", name);
    await p.setString("role", r);
    if (cid != null) await p.setInt("customerId", cid);
    await p.setStringList("permissions", permissions.toList());
  }

  /// المدير يملك كل شيء؛ غيره حسب منح المدير له (الخادم يفرض أيضاً)
  static bool has(String permission) => role == "Admin" || permissions.contains(permission);

  // العنوان ثابت ولا يتغير من الواجهة
  static Future<void> setBaseUrl(String url) async {}

  static Future<void> refreshSettings() async {
    try {
      final s = await call("/api/settings", auth: false);
      if (s is Map && s["currencyLabel"] != null) currencyLabel = s["currencyLabel"];
    } catch (_) { /* الافتراضي: ريال */ }
  }

  static Future<void> logout() async {
    final p = await SharedPreferences.getInstance();
    token = null; fullName = null; role = null; customerId = null;
    await p.remove("token"); await p.remove("fullName");
    await p.remove("role"); await p.remove("customerId");
  }

  /// تنزيل ملف محمي بالتوكن (صورة إشعار) كبايتات لعرضها داخل التطبيق
  static Future<Uint8List> download(String path) async {
    final uri = Uri.parse("$baseUrl$path");
    final res = await http.get(uri, headers: token != null ? {"Authorization": "Bearer $token"} : {});
    if (res.statusCode >= 400) throw Exception("خطأ ${res.statusCode}");
    return res.bodyBytes;
  }

  // رفع ملف (صورة إشعار تحويل) بنفس جلسة الدخول
  static Future<dynamic> upload(String path, String filePath) async {
    final uri = Uri.parse("$baseUrl$path");
    final req = http.MultipartRequest("POST", uri);
    if (token != null) req.headers["Authorization"] = "Bearer $token";
    req.files.add(await http.MultipartFile.fromPath("file", filePath));
    final res = await http.Response.fromStream(await req.send());
    final data = res.body.isEmpty ? null : jsonDecode(res.body);
    if (res.statusCode >= 400) {
      throw Exception(data is Map && data["message"] != null ? data["message"] : "خطأ ${res.statusCode}");
    }
    return data;
  }

  static Future<dynamic> call(String path,
      {String method = "GET", Map<String, dynamic>? body, bool auth = true}) async {
    final headers = {"Content-Type": "application/json"};
    if (auth && token != null) headers["Authorization"] = "Bearer $token";
    final uri = Uri.parse("$baseUrl$path");
    http.Response res;
    switch (method) {
      case "POST": res = await http.post(uri, headers: headers, body: jsonEncode(body)); break;
      case "PUT": res = await http.put(uri, headers: headers, body: jsonEncode(body)); break;
      case "DELETE": res = await http.delete(uri, headers: headers); break;
      default: res = await http.get(uri, headers: headers);
    }
    final data = res.body.isEmpty ? null : jsonDecode(res.body);
    if (res.statusCode >= 400) {
      throw Exception(data is Map && data["message"] != null ? data["message"] : "خطأ ${res.statusCode}");
    }
    return data;
  }
}

String fmtPrice(dynamic n) {
  final v = (n is num) ? n : num.tryParse("$n") ?? 0;
  return "${v.toStringAsFixed(v == v.roundToDouble() ? 0 : 2)} ${Api.currencyLabel}";
}

String fmtDate(String? iso) {
  if (iso == null) return "";
  try {
    final d = DateTime.parse(iso).toLocal();
    return "${d.year}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')} ${d.hour.toString().padLeft(2, '0')}:${d.minute.toString().padLeft(2, '0')}";
  } catch (_) { return iso; }
}

const orderStatuses = {
  "New": "جديد", "Preparing": "قيد التجهيز", "Ready": "جاهز",
  "OutForDelivery": "في الطريق", "Delivered": "تم التوصيل", "Cancelled": "ملغي",
};

String newGuid() {
  final r = Random.secure();
  final b = List<int>.generate(16, (_) => r.nextInt(256));
  b[6] = (b[6] & 0x0f) | 0x40;
  b[8] = (b[8] & 0x3f) | 0x80;
  String h(int i) => b[i].toRadixString(16).padLeft(2, '0');
  return "${h(0)}${h(1)}${h(2)}${h(3)}-${h(4)}${h(5)}-${h(6)}${h(7)}-${h(8)}${h(9)}-${h(10)}${h(11)}${h(12)}${h(13)}${h(14)}${h(15)}";
}
