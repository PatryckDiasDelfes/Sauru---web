import 'package:flutter/material.dart';

class C {
  static const bg = Color(0xFFF4F2EA);
  static const surface = Colors.white;
  static const green = Color(0xFF203D30);
  static const green2 = Color(0xFF315845);
  static const orange = Color(0xFFFF5F00);
  static const amber = Color(0xFFE8982F);
  static const sand = Color(0xFFD7B968);
  static const sage = Color(0xFF527562);
  static const sage2 = Color(0xFF8EA396);
  static const line = Color(0xFFE6E4DC);
  static const muted = Color(0xFF8C8278);
  static const text = Color(0xFF1C2620);
  static const cream = Color(0xFFF7F1E9);
}

Color riskColor(String risk) => switch (risk) {
      'Crítico' => C.orange,
      'Alto' => C.amber,
      'Atenção' => const Color(0xFFB8962E),
      _ => C.sage,
    };

ThemeData buildTheme() => ThemeData(
      useMaterial3: true,
      scaffoldBackgroundColor: C.bg,
      colorScheme: ColorScheme.fromSeed(seedColor: C.green, primary: C.green, secondary: C.orange, surface: C.surface),
      textTheme: const TextTheme(
        headlineMedium: TextStyle(fontSize: 28, fontWeight: FontWeight.w700, color: C.text, letterSpacing: -.5),
        titleMedium: TextStyle(fontSize: 16, fontWeight: FontWeight.w700, color: C.text),
        bodyMedium: TextStyle(fontSize: 14, color: C.text),
        bodySmall: TextStyle(fontSize: 12, color: C.muted),
      ),
      sliderTheme: const SliderThemeData(activeTrackColor: C.orange, thumbColor: C.orange, inactiveTrackColor: C.line),
      checkboxTheme: CheckboxThemeData(fillColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? C.green : null)),
    );
