import 'package:flutter/material.dart';
import 'api.dart';
import 'theme.dart';
import 'main.dart';
import 'package:google_sign_in/google_sign_in.dart';

// معرّف عميل Google (Web) — يُستخدم كـ serverClientId ليُرجع idToken على أندرويد
const String kGoogleClientId = String.fromEnvironment('GOOGLE_CLIENT_ID', defaultValue: 'GOOGLE_CLIENT_ID_PLACEHOLDER');

class LoginPage extends StatefulWidget {
  final void Function(bool) onTheme;
  const LoginPage({super.key, required this.onTheme});
  @override
  State<LoginPage> createState() => _LoginPageState();
}

class _LoginPageState extends State<LoginPage> {
  bool staff = false;
  bool busy = false;
  bool dark = false;
  final phone = TextEditingController();
  final password = TextEditingController();

  Future<void> run(Future<void> Function() fn) async {
    setState(() => busy = true);
    try { await fn(); } catch (e) { if (mounted) showErr(context, e); }
    if (mounted) setState(() => busy = false);
  }

  Future<void> signInWithGoogle() async {
    final google = GoogleSignIn(serverClientId: kGoogleClientId, scopes: ['email', 'profile']);
    final account = await google.signIn();
    if (account == null) return; // ألغى المستخدم
    final auth = await account.authentication;
    final idToken = auth.idToken;
    if (idToken == null) throw Exception('تعذر الحصول على رمز Google');
    final r = await Api.call("/api/auth/google", method: "POST",
        body: {"idToken": idToken}, auth: false);
    await Api.saveSession(r["token"], r["fullName"], r["role"], r["customerId"], r["permissions"] as List?);
    if (r["needsPhone"] == true) {
      final ok = await askPhone();
      if (!ok) return;
    }
    goHome();
  }

    bool isYemeniPhone(String v) =>
    RegExp(r"^(\+?967|0)?7[0-9]{8}$").hasMatch(v.trim());

  Future<bool> askPhone() async {
    final c = TextEditingController();
    final ok = await showDialog<bool>(
      context: context,
      barrierDismissible: false,
      builder: (ctx) => AlertDialog(
        title: const Text("رقم الجوال"),
        content: TextField(controller: c, keyboardType: TextInputType.phone,
          textDirection: TextDirection.ltr,
          decoration: const InputDecoration(hintText: "7xxxxxxxx — للتوصيل والطلبات")),
        actions: [TextButton(onPressed: () => Navigator.pop(ctx, true), child: const Text("حفظ"))],
      ),
    );
    if (ok != true) return false;
    if (!isYemeniPhone(c.text)) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(const SnackBar(
          content: Text("أدخل رقم جوال يمني صحيح مثل 7xxxxxxxx أو 07xxxxxxxx")));
      }
      return askPhone();
    }
    await Api.call("/api/auth/me/phone", method: "PUT", body: {"phone": c.text.trim()});
    return true;
  }

  void goHome() {
    Navigator.of(context).pushReplacement(MaterialPageRoute(
      builder: (_) => HomeRouter(onTheme: widget.onTheme)));
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text("كيو ماركت"), actions: [
        IconButton(
          icon: Icon(dark ? Icons.light_mode : Icons.dark_mode),
          onPressed: () { setState(() => dark = !dark); widget.onTheme(dark); },
        )
      ]),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(20),
        child: Column(children: [
          const SizedBox(height: 12),
          const QLogo(size: 90),
          const SizedBox(height: 8),
          const Text("أهلاً بك في كيو ماركت", style: TextStyle(fontSize: 20, fontWeight: FontWeight.w900)),
          const SizedBox(height: 20),
          SegmentedButton<bool>(
            segments: const [
              ButtonSegment(value: false, label: Text("زبون")),
              ButtonSegment(value: true, label: Text("موظف")),
            ],
            selected: {staff},
            onSelectionChanged: (s) => setState(() { staff = s.first; }),
          ),
          const SizedBox(height: 16),
          if (staff)
            TextField(controller: phone, keyboardType: TextInputType.phone,
              textDirection: TextDirection.ltr,
              decoration: const InputDecoration(labelText: "رقم الجوال", hintText: "7xxxxxxxx")),
          const SizedBox(height: 12),
          if (staff)
            TextField(controller: password, obscureText: true, textDirection: TextDirection.ltr,
              decoration: const InputDecoration(labelText: "كلمة المرور")),
          const SizedBox(height: 20),
          SizedBox(width: double.infinity, child: ElevatedButton(
            onPressed: busy ? null : () => run(() async {
              if (staff) {
                final r = await Api.call("/api/auth/login", method: "POST",
                    body: {"phone": phone.text.trim(), "password": password.text}, auth: false);
                await Api.saveSession(r["token"], r["fullName"], r["role"], r["customerId"], r["permissions"] as List?);
                goHome();
              } else {
                await signInWithGoogle();
              }
            }),
            child: Text(busy ? "…" : staff ? "دخول" : "الدخول بحساب Google"),
          )),
        ]),
      ),
    );
  }
}
