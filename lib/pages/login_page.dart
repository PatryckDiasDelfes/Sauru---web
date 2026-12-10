import 'package:flutter/material.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/common.dart';

class LoginPage extends StatefulWidget {
  const LoginPage({super.key});

  @override
  State<LoginPage> createState() => _LoginPageState();
}

class _LoginPageState extends State<LoginPage> {
  final _loginController = TextEditingController(text: 'gestor.regional');
  final _passwordController = TextEditingController(text: 'Sauru@2026');
  bool _obscurePassword = true;

  @override
  void dispose() {
    _loginController.dispose();
    _passwordController.dispose();
    super.dispose();
  }

  void _fillDemoCredentials(String login) {
    setState(() {
      _loginController.text = login;
      _passwordController.text = 'Sauru@2026';
    });
  }

  Future<void> _submit() async {
    final s = AppScope.of(context);
    if (s.authBusy) return;
    await s.login(_loginController.text, _passwordController.text);
  }

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    return Scaffold(
      backgroundColor: C.bg,
      body: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 440),
            child: Column(mainAxisSize: MainAxisSize.min, children: [
              Row(mainAxisAlignment: MainAxisAlignment.center, children: [
                Container(
                  width: 44,
                  height: 44,
                  alignment: Alignment.center,
                  decoration: BoxDecoration(color: C.orange, borderRadius: BorderRadius.circular(12)),
                  child: const Text('S', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w800, fontSize: 22)),
                ),
                const SizedBox(width: 12),
                const Flexible(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text('SAURU', overflow: TextOverflow.ellipsis, style: TextStyle(color: C.green, fontWeight: FontWeight.w800, fontSize: 22, letterSpacing: 1.5)),
                    Text('INTELIGÊNCIA TERRITORIAL EM SAÚDE · SC', overflow: TextOverflow.ellipsis, style: TextStyle(color: C.muted, fontSize: 10, letterSpacing: 1.1)),
                  ]),
                ),
              ]),
              const SizedBox(height: 24),
              Panel(
                padding: const EdgeInsets.all(28),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  const Eyebrow('ACESSO AO PAINEL REGIONAL', color: C.green2),
                  const SizedBox(height: 6),
                  Text('Entrar no SAURU', style: Theme.of(context).textTheme.headlineMedium?.copyWith(fontSize: 24)),
                  const SizedBox(height: 6),
                  const Text(
                    'Monitore alertas críticos de ocupação de leitos SUS e simule remanejamentos preventivos em Santa Catarina.',
                    style: TextStyle(color: C.muted, height: 1.4),
                  ),
                  const SizedBox(height: 20),
                  if (s.authError != null) ...[
                    Note(strong: 'Falha na autenticação.', text: s.authError!, critical: true),
                  ],
                  TextField(
                    key: const Key('login_identifier_field'),
                    controller: _loginController,
                    textInputAction: TextInputAction.next,
                    decoration: InputDecoration(
                      labelText: 'Usuário ou e-mail',
                      prefixIcon: const Icon(Icons.person_outline),
                      border: OutlineInputBorder(borderRadius: BorderRadius.circular(10)),
                    ),
                  ),
                  const SizedBox(height: 14),
                  TextField(
                    key: const Key('login_password_field'),
                    controller: _passwordController,
                    obscureText: _obscurePassword,
                    textInputAction: TextInputAction.done,
                    onSubmitted: (_) => _submit(),
                    decoration: InputDecoration(
                      labelText: 'Senha',
                      prefixIcon: const Icon(Icons.lock_outline),
                      suffixIcon: IconButton(
                        icon: Icon(_obscurePassword ? Icons.visibility_outlined : Icons.visibility_off_outlined),
                        onPressed: () => setState(() => _obscurePassword = !_obscurePassword),
                      ),
                      border: OutlineInputBorder(borderRadius: BorderRadius.circular(10)),
                    ),
                  ),
                  const SizedBox(height: 18),
                  SizedBox(
                    width: double.infinity,
                    child: FilledButton(
                      key: const Key('login_submit_button'),
                      onPressed: s.authBusy ? null : _submit,
                      style: FilledButton.styleFrom(
                        backgroundColor: C.green,
                        padding: const EdgeInsets.symmetric(vertical: 16),
                        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
                      ),
                      child: s.authBusy
                          ? const SizedBox(
                              width: 20,
                              height: 20,
                              child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white),
                            )
                          : const Text('Entrar no painel', style: TextStyle(fontWeight: FontWeight.w700)),
                    ),
                  ),
                  const SizedBox(height: 18),
                  Container(
                    width: double.infinity,
                    padding: const EdgeInsets.all(12),
                    decoration: BoxDecoration(
                      color: C.cream,
                      borderRadius: BorderRadius.circular(10),
                      border: Border.all(color: C.line),
                    ),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      const Row(children: [
                        Icon(Icons.key_outlined, size: 16, color: C.green2),
                        SizedBox(width: 8),
                        Expanded(
                          child: Text(
                            'Acesso rápido de demonstração (senha Sauru@2026):',
                            style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: C.text),
                          ),
                        ),
                      ]),
                      const SizedBox(height: 8),
                      Wrap(spacing: 8, runSpacing: 8, children: [
                        ActionChip(
                          key: const Key('quick_fill_manager'),
                          avatar: const Icon(Icons.admin_panel_settings_outlined, size: 16, color: C.green),
                          label: const Text('Gestor Regional (gestor.regional)', style: TextStyle(fontSize: 12)),
                          backgroundColor: Colors.white,
                          side: const BorderSide(color: C.line),
                          onPressed: () => _fillDemoCredentials('gestor.regional'),
                        ),
                        ActionChip(
                          key: const Key('quick_fill_standard_user'),
                          avatar: const Icon(Icons.person_outline, size: 16, color: C.green2),
                          label: const Text('Usuário Comum (usuario.padrao)', style: TextStyle(fontSize: 12)),
                          backgroundColor: Colors.white,
                          side: const BorderSide(color: C.line),
                          onPressed: () => _fillDemoCredentials('usuario.padrao'),
                        ),
                      ]),
                    ]),
                  ),
                ]),
              ),
              const SizedBox(height: 16),
              const Wrap(
                spacing: 8,
                runSpacing: 8,
                alignment: WrapAlignment.center,
                children: [
                  SourceBadge('CNES · SIH/SUS · IBGE'),
                  SimulatedBadge(label: 'Dados agregados · Sem PII'),
                ],
              ),
            ]),
          ),
        ),
      ),
    );
  }
}
