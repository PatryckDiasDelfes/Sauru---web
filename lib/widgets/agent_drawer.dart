import 'dart:math' as math;
import 'package:flutter/material.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/common.dart';

class AgentDrawer extends StatefulWidget {
  const AgentDrawer({super.key});

  @override
  State<AgentDrawer> createState() => _AgentDrawerState();
}

class _AgentDrawerState extends State<AgentDrawer> {
  final _controller = TextEditingController();

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  Future<void> _send([String? preset]) async {
    final text = (preset ?? _controller.text).trim();
    if (text.isEmpty) return;
    _controller.clear();
    await AppScope.of(context).sendAgentMessage(text);
  }

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final regionName = s.overview?.region.name ?? s.selectedRegionId;

    return Drawer(
      width: math.min(440, MediaQuery.sizeOf(context).width * 0.92),
      backgroundColor: C.bg,
      child: SafeArea(
        child: Column(children: [
          Container(
            padding: const EdgeInsets.fromLTRB(20, 16, 12, 16),
            decoration: const BoxDecoration(color: C.green),
            child: Row(children: [
              Container(
                padding: const EdgeInsets.all(8),
                decoration: BoxDecoration(color: C.orange, borderRadius: BorderRadius.circular(10)),
                child: const Icon(Icons.auto_awesome, color: Colors.white, size: 18),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  const Text('Assistente IA · SAURU', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: 16)),
                  Text(
                    'CIR $regionName · ${BedTypes.label(s.bedType)} · ${fmtMonthLabel(s.referenceMonth)}',
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(color: Colors.white70, fontSize: 12),
                  ),
                ]),
              ),
              IconButton(
                onPressed: () => Navigator.of(context).maybePop(),
                icon: const Icon(Icons.close, color: Colors.white70),
                tooltip: 'Fechar assistente',
              ),
            ]),
          ),
          Container(
            width: double.infinity,
            padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 10),
            decoration: const BoxDecoration(color: C.cream, border: Border(bottom: BorderSide(color: C.line))),
            child: const Text(
              'Respostas baseadas exclusivamente nas tools oficiais (previsão regional, receptores e simulação). Guardrail RN-08 ativo: nunca recomenda destino ≥ 85%.',
              style: TextStyle(fontSize: 11, color: C.muted, height: 1.35),
            ),
          ),
          Expanded(
            child: s.agentMessages.isEmpty
                ? _EmptyAgentView(onQuickPrompt: _send)
                : ListView.separated(
                    padding: const EdgeInsets.all(16),
                    itemCount: s.agentMessages.length,
                    separatorBuilder: (_, __) => const SizedBox(height: 12),
                    itemBuilder: (context, index) {
                      final msg = s.agentMessages[index];
                      return _MessageBubble(
                        message: msg,
                        onApplyAction: (msg.suggestedAction == null || !s.hasModule(AppModules.planning))
                            ? null
                            : () async {
                                final nav = Navigator.of(context);
                                await s.applySuggestedAction(msg.suggestedAction!);
                                if (nav.canPop()) nav.pop();
                              },
                      );
                    },
                  ),
          ),
          if (s.agentBusy)
            const Padding(
              padding: EdgeInsets.symmetric(horizontal: 16, vertical: 6),
              child: Row(children: [
                SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2, color: C.green)),
                SizedBox(width: 10),
                Text('Consultando previsão, receptores e simulação...', style: TextStyle(fontSize: 12, color: C.muted)),
              ]),
            ),
          Container(
            padding: const EdgeInsets.all(12),
            decoration: const BoxDecoration(color: Colors.white, border: Border(top: BorderSide(color: C.line))),
            child: Row(children: [
              Expanded(
                child: TextField(
                  key: const Key('agent_input_field'),
                  controller: _controller,
                  textInputAction: TextInputAction.send,
                  onSubmitted: (_) => _send(),
                  decoration: InputDecoration(
                    hintText: 'Pergunte ao Assistente IA...',
                    isDense: true,
                    border: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: const BorderSide(color: C.line)),
                    enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: const BorderSide(color: C.line)),
                  ),
                ),
              ),
              const SizedBox(width: 8),
              FilledButton(
                key: const Key('agent_send_button'),
                onPressed: s.agentBusy ? null : _send,
                style: FilledButton.styleFrom(
                  backgroundColor: C.green,
                  padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
                ),
                child: const Icon(Icons.send_rounded, size: 18),
              ),
            ]),
          ),
        ]),
      ),
    );
  }
}

class _EmptyAgentView extends StatelessWidget {
  final ValueChanged<String> onQuickPrompt;
  const _EmptyAgentView({required this.onQuickPrompt});

  static const _prompts = [
    'Qual município apresenta sobrecarga crítica e qual remanejamento seguro você recomenda?',
    'Quais municípios receptores estão em faixa Normal com folga segura?',
    'Simule a transferência preventiva mínima para tirar a origem da zona crítica.',
  ];

  @override
  Widget build(BuildContext context) {
    return ListView(
      padding: const EdgeInsets.all(20),
      children: [
        const Eyebrow('SUGESTÕES RÁPIDAS', color: C.green2),
        const SizedBox(height: 8),
        const Text(
          'Peça uma análise direta sobre a Região de Saúde selecionada:',
          style: TextStyle(color: C.muted, fontSize: 13),
        ),
        const SizedBox(height: 12),
        for (final p in _prompts)
          Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: OutlinedButton(
              onPressed: () => onQuickPrompt(p),
              style: OutlinedButton.styleFrom(
                alignment: Alignment.centerLeft,
                foregroundColor: C.text,
                backgroundColor: Colors.white,
                side: const BorderSide(color: C.line),
                padding: const EdgeInsets.all(14),
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
              ),
              child: Text(p, style: const TextStyle(fontSize: 13)),
            ),
          ),
      ],
    );
  }
}

class _MessageBubble extends StatelessWidget {
  final AgentChatMessage message;
  final VoidCallback? onApplyAction;

  const _MessageBubble({required this.message, this.onApplyAction});

  @override
  Widget build(BuildContext context) {
    if (message.isUser) {
      return Align(
        alignment: Alignment.centerRight,
        child: Container(
          constraints: const BoxConstraints(maxWidth: 320),
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(color: C.green, borderRadius: BorderRadius.circular(12)),
          child: Text(message.text, style: const TextStyle(color: Colors.white, height: 1.4)),
        ),
      );
    }

    final isLive = message.mode == 'llm' || message.mode == 'live';
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: C.line),
      ),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Wrap(spacing: 6, runSpacing: 6, children: [
          if (message.mode != null)
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
              decoration: BoxDecoration(
                color: (isLive ? C.statusNormal : C.green2).withValues(alpha: .12),
                borderRadius: BorderRadius.circular(16),
              ),
              child: Text(
                isLive ? 'LLM ao vivo' : 'Modo local determinístico',
                style: TextStyle(
                  fontSize: 11,
                  fontWeight: FontWeight.w700,
                  color: isLive ? C.statusNormal : C.green2,
                ),
              ),
            ),
          if (message.guardrailApplied)
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
              decoration: BoxDecoration(
                color: C.statusCritical.withValues(alpha: .12),
                borderRadius: BorderRadius.circular(16),
              ),
              child: const Text(
                'Guardrail RN-08 ativo',
                style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: C.statusCritical),
              ),
            ),
        ]),
        const SizedBox(height: 8),
        Text(message.text, style: const TextStyle(height: 1.45)),
        if (message.toolsExecuted.isNotEmpty) ...[
          const SizedBox(height: 10),
          const Text('Tools executadas', style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: C.muted)),
          const SizedBox(height: 6),
          for (final t in message.toolsExecuted)
            Container(
              width: double.infinity,
              margin: const EdgeInsets.only(bottom: 6),
              padding: const EdgeInsets.all(8),
              decoration: BoxDecoration(
                color: C.cream,
                borderRadius: BorderRadius.circular(8),
                border: Border.all(color: C.line),
              ),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(t.tool, style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: C.green)),
                if (t.summary.isNotEmpty)
                  Text(t.summary, style: const TextStyle(fontSize: 11, color: C.muted)),
              ]),
            ),
        ],
        if (message.suggestedAction != null && onApplyAction != null) ...[
          const SizedBox(height: 10),
          Container(
            width: double.infinity,
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(
              color: C.green.withValues(alpha: .06),
              borderRadius: BorderRadius.circular(10),
              border: Border.all(color: C.green.withValues(alpha: .25)),
            ),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Wrap(
                spacing: 8,
                runSpacing: 6,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  Eyebrow('AÇÃO SUGERIDA (SIMULAÇÃO)', color: C.green),
                  SimulatedBadge(),
                ],
              ),
              const SizedBox(height: 6),
              Text(
                '${message.suggestedAction!.originName} → ${message.suggestedAction!.destinationName} · '
                '${message.suggestedAction!.bedCount} leito(s) de ${BedTypes.label(message.suggestedAction!.bedType)}',
                style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13),
              ),
              const SizedBox(height: 10),
              SizedBox(
                width: double.infinity,
                child: FilledButton.icon(
                  key: const Key('apply_agent_action_button'),
                  onPressed: onApplyAction,
                  icon: const Icon(Icons.play_arrow_rounded, size: 18),
                  label: const Text('Aplicar na simulação'),
                  style: FilledButton.styleFrom(
                    backgroundColor: C.orange,
                    shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
                  ),
                ),
              ),
            ]),
          ),
        ],
      ]),
    );
  }
}
