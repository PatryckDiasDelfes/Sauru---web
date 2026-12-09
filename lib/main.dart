import 'package:material_ui/material_ui.dart';

import 'app/app_shell.dart';
import 'presentation/theme.dart';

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
