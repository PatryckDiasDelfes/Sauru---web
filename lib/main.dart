import 'package:flutter/material.dart';
import 'theme.dart';
import 'app_shell.dart';

void main() => runApp(const SauruApp());

class SauruApp extends StatelessWidget {
  const SauruApp({super.key});

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'SAURU · Health Intelligence',
      debugShowCheckedModeBanner: false,
      theme: buildTheme(),
      home: const AppShell(),
    );
  }
}
