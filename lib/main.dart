import 'package:flutter/material.dart';
import 'app_shell.dart';
import 'pages/login_page.dart';
import 'services/api_client.dart';
import 'state.dart';
import 'theme.dart';

void main() => runApp(const SauruApp());

class SauruApp extends StatefulWidget {
  final SauruApiClient? apiClient;

  const SauruApp({super.key, this.apiClient});

  @override
  State<SauruApp> createState() => _SauruAppState();
}

class _SauruAppState extends State<SauruApp> {
  late final AppState _state = AppState(apiClient: widget.apiClient);

  @override
  void dispose() {
    _state.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return AppScope(
      state: _state,
      child: ListenableBuilder(
        listenable: _state,
        builder: (context, _) => MaterialApp(
          title: 'SAURU · Inteligência Territorial em Saúde',
          debugShowCheckedModeBanner: false,
          theme: buildTheme(),
          home: _state.isAuthenticated ? const AppShell() : const LoginPage(),
        ),
      ),
    );
  }
}
