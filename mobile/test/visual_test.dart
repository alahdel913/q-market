import 'dart:io';

import 'package:flutter/services.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:qmarket_app/api.dart';
import 'package:qmarket_app/theme.dart';
import 'package:qmarket_app/pages_customer.dart';
import 'package:qmarket_app/pages_staff.dart';

Widget wrap(Widget child) => MaterialApp(
      debugShowCheckedModeBanner: false,
      theme: qTheme(Brightness.light),
      locale: const Locale("ar"),
      supportedLocales: const [Locale("ar")],
      localizationsDelegates: const [
        GlobalMaterialLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
      ],
      // نفس بناء التطبيق الحقيقي: RTL + خلفية كيو ماركت المتدرجة، فوق خلفية معتمة
      // (سطح لقطة الاختبار شفاف افتراضياً ويظهر أسودَ في بعض العارضات)
      builder: (context, c) => Container(color: const Color(0xFFF7FAF7),
        child: Directionality(textDirection: TextDirection.rtl, child: AppBackground(child: c!))),
      home: child,
    );

class _RealHttp extends HttpOverrides {}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  setUpAll(() async {
    HttpOverrides.global = _RealHttp();
    // خط Cairo الحقيقي بدل خط الاختبار (مربعات)
    final bytes = await File('assets/fonts/Cairo-Regular.ttf').readAsBytes();
    final loader = FontLoader('Cairo')
      ..addFont(Future.value(ByteData.view(Uint8List.fromList(bytes).buffer)));
    await loader.load();
    // خط أيقونات Material الحقيقي (بيئة الاختبار تستبدله بمربعات افتراضياً)
    const iconPath = String.fromEnvironment('ICONS_FONT',
      defaultValue: '/home/sandbox/flutter/bin/cache/artifacts/material_fonts/MaterialIcons-Regular.otf');
    final iconBytes = await File(iconPath).readAsBytes();
    final iconLoader = FontLoader('MaterialIcons')
      ..addFont(Future.value(ByteData.view(Uint8List.fromList(iconBytes).buffer)));
    await iconLoader.load();
    Api.baseUrl = "http://127.0.0.1:8921";
    Api.token = "visual-test-token";
    Api.role = "Delivery";
  });

  testWidgets('checkout page render', (tester) async {
    tester.view.physicalSize = const Size(1080, 2400);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.reset);
    Cart.clear();
    Cart.add({"id": 1, "name": "حليب نيدو 400غ", "salePrice": 3000, "inStock": true});
    Cart.add({"id": 2, "name": "أرز بسمتي 5ك", "salePrice": 1500, "inStock": true});
    await tester.runAsync(() async {
      await tester.pumpWidget(wrap(const CheckoutPage()));
      await Future.delayed(const Duration(seconds: 2));
    });
    await tester.pump();
    await expectLater(find.byType(MaterialApp), matchesGoldenFile('checkout.png'));
    await tester.runAsync(() async {
      await tester.pumpWidget(const SizedBox());
      await Future.delayed(const Duration(milliseconds: 300));
    });
  });

  testWidgets('courier delivery home render', (tester) async {
    tester.view.physicalSize = const Size(1080, 2400);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.reset);
    await tester.runAsync(() async {
      await tester.pumpWidget(wrap(DeliveryHome(onTheme: (_) {})));
      await Future.delayed(const Duration(seconds: 2));
    });
    await tester.pump();
    await expectLater(find.byType(MaterialApp), matchesGoldenFile('courier.png'));
  });
}
