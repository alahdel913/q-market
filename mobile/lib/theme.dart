import 'package:flutter/material.dart';

const kGreen = Color(0xFF0B3D2E);
const kGreenLight = Color(0xFF1F5242);
const kGold = Color(0xFFC9A227);
const kGoldLight = Color(0xFFE3C65C);

ThemeData qTheme(Brightness b) {
  final dark = b == Brightness.dark;
  final scheme = ColorScheme.fromSeed(
    seedColor: kGreen, brightness: b, primary: dark ? kGold : kGreen,
    secondary: kGold,
  );
  return ThemeData(
    useMaterial3: true, colorScheme: scheme, fontFamily: "Cairo",
    scaffoldBackgroundColor: Colors.transparent,
    appBarTheme: const AppBarTheme(backgroundColor: kGreen, foregroundColor: Colors.white),
    elevatedButtonTheme: ElevatedButtonThemeData(
      style: ElevatedButton.styleFrom(
        backgroundColor: dark ? kGold : kGreen,
        foregroundColor: dark ? kGreen : Colors.white,
        textStyle: const TextStyle(fontFamily: "Cairo", fontWeight: FontWeight.bold, fontSize: 16),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
        padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 20),
      ),
    ),
    inputDecorationTheme: InputDecorationTheme(
      border: OutlineInputBorder(borderRadius: BorderRadius.circular(14)),
      contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
    ),
    cardTheme: CardTheme(
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
      elevation: 1,
    ),
  );
}

class QLogo extends StatelessWidget {
  final double size;
  const QLogo({super.key, this.size = 64});
  @override
  Widget build(BuildContext context) {
    return Image.asset("assets/logo.png", width: size, height: size,
        errorBuilder: (_, __, ___) => CircleAvatar(
          radius: size / 2, backgroundColor: kGreen,
          child: Text("Q", style: TextStyle(color: kGold, fontSize: size * .55, fontWeight: FontWeight.w900)),
        ));
  }
}

void showErr(BuildContext c, Object e) {
  ScaffoldMessenger.of(c).showSnackBar(SnackBar(
    content: Text(e.toString().replaceFirst("Exception: ", "")),
    backgroundColor: Colors.red.shade700,
  ));
}
void showOk(BuildContext c, String msg) {
  ScaffoldMessenger.of(c).showSnackBar(SnackBar(content: Text(msg), backgroundColor: kGreen));
}

/// خلفية التطبيق: تدرج هادئ بلون الهوية مع لمعة ذهبية خفيفة وعلامة Q باهتة —
/// مقروءة في الوضعين الفاتح والداكن، والبطاقات تبقى فوقها بوضوح.
class AppBackground extends StatelessWidget {
  final Widget child;
  const AppBackground({super.key, required this.child});

  @override
  Widget build(BuildContext context) {
    final dark = Theme.of(context).brightness == Brightness.dark;
    return Container(
      decoration: BoxDecoration(
        gradient: LinearGradient(
          begin: Alignment.topRight, end: Alignment.bottomLeft,
          colors: dark
              ? const [Color(0xFF06231B), Color(0xFF0B3D2E)]
              : const [Color(0xFFF7FAF7), Color(0xFFE7F0E9)],
        ),
      ),
      child: CustomPaint(
        painter: _BgPainter(dark: dark),
        child: child,
      ),
    );
  }
}

class _BgPainter extends CustomPainter {
  final bool dark;
  _BgPainter({required this.dark});

  @override
  void paint(Canvas canvas, Size size) {
    // لمعة خضراء أعلى الصفحة
    final glowTop = Paint()
      ..color = kGreenLight.withOpacity(dark ? 0.35 : 0.10)
      ..maskFilter = const MaskFilter.blur(BlurStyle.normal, 120);
    canvas.drawCircle(Offset(size.width * .85, -size.height * .05), size.width * .55, glowTop);
    // لمعة ذهبية أسفل الصفحة
    final glowGold = Paint()
      ..color = kGold.withOpacity(dark ? 0.16 : 0.10)
      ..maskFilter = const MaskFilter.blur(BlurStyle.normal, 140);
    canvas.drawCircle(Offset(size.width * .05, size.height * 1.02), size.width * .6, glowGold);
    // علامة Q كبيرة باهتة في الزاوية
    final tp = TextPainter(
      text: TextSpan(
        text: "Q",
        style: TextStyle(
          fontFamily: "Cairo", fontWeight: FontWeight.w900,
          fontSize: size.width * .9,
          color: (dark ? kGold : kGreen).withOpacity(dark ? 0.05 : 0.04),
        ),
      ),
      textDirection: TextDirection.ltr,
    )..layout();
    tp.paint(canvas, Offset(size.width * .38, size.height - tp.height * .62));
  }

  @override
  bool shouldRepaint(covariant _BgPainter old) => old.dark != dark;
}
