import 'package:flutter/material.dart';
import 'theme.dart';
import 'app_shell.dart';
import 'data/local/sauru_database.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  final database = SauruDatabase();
  await database.customSelect('SELECT 1').get();
  runApp(SauruApp(database: database));
}

class SauruApp extends StatelessWidget {
  const SauruApp({super.key, required this.database});

  final SauruDatabase database;

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'SAURU · Health Intelligence',
      debugShowCheckedModeBanner: false,
      theme: buildTheme(),
      home: AppShell(database: database),
    );
  }
}
