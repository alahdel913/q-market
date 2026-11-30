import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'api.dart';
import 'theme.dart';
import 'pages_login.dart';
import 'pages_customer.dart';
import 'pages_staff.dart';

void main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await Api.load();
  Api.refreshSettings();
  runApp(const QMarketApp());
}

class QMarketApp extends StatefulWidget {
  const QMarketApp({super.key});
  @override
  State<QMarketApp> createState() => _QMarketAppState();
}

class _QMarketAppState extends State<QMarketApp> {
  ThemeMode mode = ThemeMode.system;
  void toggleTheme(bool dark) => setState(() => mode = dark ? ThemeMode.dark : ThemeMode.light);

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: "كيو ماركت",
      debugShowCheckedModeBanner: false,
      theme: qTheme(Brightness.light),
      darkTheme: qTheme(Brightness.dark),
      themeMode: mode,
      locale: const Locale("ar"),
      supportedLocales: const [Locale("ar")],
      localizationsDelegates: const [
        GlobalMaterialLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
      ],
      builder: (context, child) => Directionality(textDirection: TextDirection.rtl, child: AppBackground(child: child!)),
      home: Api.token == null
          ? LoginPage(onTheme: toggleTheme)
          : HomeRouter(onTheme: toggleTheme),
    );
  }
}

class HomeRouter extends StatelessWidget {
  final void Function(bool) onTheme;
  const HomeRouter({super.key, required this.onTheme});
  @override
  Widget build(BuildContext context) {
    switch (Api.role) {
      case "Admin":
      case "Cashier":
        return StaffHome(onTheme: onTheme, isAdmin: Api.role == "Admin");
      case "Delivery":
        return DeliveryHome(onTheme: onTheme);
      default:
        return CustomerHome(onTheme: onTheme);
    }
  }
}
