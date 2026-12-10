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
  final _scrollController = ScrollController();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) AppScope.of(context).refreshAgentStatus();
    });
  }

  @override
  void dispose() {
    _controller.dispose();
    _scrollController.dispose();
    super.dispose();
  }

  void _scrollToBottom() {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (_scrollController.hasClients) {
        _scrollController.animateTo(
          _scrollController.position.maxScrollExtent,
          duration: const Duration(milliseconds: 220),
          curve: Curves.easeOut,
        );
      }
    });
  }

  Future<void> _send([String? preset]) async {
    final text = (preset ?? _controller.text).trim();
    if (text.isEmpty) return;
    _controller.clear();
    _scrollToBottom();
    await AppScope.of(context).sendAgentMessage(text);
    _scrollToBottom();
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
            padding: const EdgeInsets.fromLTRB(20, 14, 12, 14),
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
              if (s.agentMessages.isNotEmpty)
                IconButton(
                  key: const Key('clear_agent_chat_button'),
                  onPressed: s.agentBusy ? null : s.clearAgentConversation,
                  icon: const Icon(Icons.delete_sweep_outlined, color: Colors.white70, size: 20),
                  tooltip: 'Limpar conversa',
                ),
              IconButton(
                onPressed: () => Navigator.of(context).maybePop(),
                icon: const Icon(Icons.close, color: Colors.white70),
                tooltip: 'Fechar assistente',
              ),
            ]),
          ),
          if (s.agentIsLocalMode)
            Container(
              key: const Key('agent_local_mode_badge'),
              width: double.infinity,
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 7),
              decoration: BoxDecoration(
                color: C.statusAttention.withValues(alpha: .14),
                border: Border(bottom: BorderSide(color: C.statusAttention.withValues(alpha: .35))),
              ),
              child: const Row(children: [
                Icon(Icons.cloud_off_rounded, size: 15, color: Color(0xFF8C5D00)),
                SizedBox(width: 8),
                Expanded(
                  child: Text(
                    'Modo local determinístico · API LLM offline',
                    style: TextStyle(fontSize: 11.5, fontWeight: FontWeight.w700, color: Color(0xFF7A5000)),
                  ),
                ),
              ]),
            ),
          Expanded(
            child: s.agentMessages.isEmpty
                ? _EmptyAgentView(onQuickPrompt: _send)
                : ListView.separated(
                    controller: _scrollController,
                    padding: const EdgeInsets.fromLTRB(16, 16, 16, 20),
                    itemCount: s.agentMessages.length,
                    separatorBuilder: (_, __) => const SizedBox(height: 12),
                    itemBuilder: (context, index) {
                      final msg = s.agentMessages[index];
                      final isLatest = index == s.agentMessages.length - 1;
                      final targetRegion = msg.suggestedAction?.regionId ?? s.selectedRegionId;
                      final canApplyAction = msg.suggestedAction != null && s.hasModule(AppModules.planning, targetRegion);
                      final regionSwitch = msg.suggestedRegionSwitch;
                      final canSwitchRegion = regionSwitch != null &&
                          regionSwitch.regionId != s.selectedRegionId &&
                          s.allowedRegionsForCurrentPage.any((r) => r.regionId == regionSwitch.regionId);

                      return _MessageBubble(
                        message: msg,
                        showFollowUps: isLatest && !s.agentBusy,
                        onFollowUpTap: _send,
                        onSwitchRegion: !canSwitchRegion
                            ? null
                            : () async {
                                await s.selectRegion(regionSwitch.regionId);
                              },
                        onApplyAction: !canApplyAction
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
                SizedBox(width: 15, height: 15, child: CircularProgressIndicator(strokeWidth: 2, color: C.green)),
                SizedBox(width: 10),
                Text('Analisando dados oficiais...', style: TextStyle(fontSize: 12, color: C.muted)),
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
    'Qual município com maior lotação?',
    'Qual município com menor capacidade?',
    'Quais municípios receptores estão em faixa Normal com folga segura?',
    'Simule a transferência preventiva mínima para tirar a origem da zona crítica.',
  ];

  @override
  Widget build(BuildContext context) {
    return ListView(
      padding: const EdgeInsets.all(20),
      children: [
        const Eyebrow('PERGUNTAS RÁPIDAS', color: C.green2),
        const SizedBox(height: 8),
        const Text(
          'Converse naturalmente sobre ocupação, previsões, receptores ou simulações de leitos:',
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
        const SizedBox(height: 8),
        const Text(
          'Respostas baseadas exclusivamente em dados oficiais SUS (CNES, SIH/SUS e IBGE), com guardrail RN-08 (< 85%).',
          style: TextStyle(fontSize: 11, color: C.muted, height: 1.35),
        ),
      ],
    );
  }
}

class _MessageBubble extends StatefulWidget {
  final AgentChatMessage message;
  final bool showFollowUps;
  final ValueChanged<String>? onFollowUpTap;
  final VoidCallback? onSwitchRegion;
  final VoidCallback? onApplyAction;

  const _MessageBubble({
    required this.message,
    this.showFollowUps = false,
    this.onFollowUpTap,
    this.onSwitchRegion,
    this.onApplyAction,
  });

  @override
  State<_MessageBubble> createState() => _MessageBubbleState();
}

class _MessageBubbleState extends State<_MessageBubble> {
  bool _toolsExpanded = false;

  @override
  Widget build(BuildContext context) {
    final message = widget.message;

    if (message.isUser) {
      return Align(
        alignment: Alignment.centerRight,
        child: Container(
          constraints: const BoxConstraints(maxWidth: 320),
          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 11),
          decoration: BoxDecoration(
            color: C.green,
            borderRadius: const BorderRadius.only(
              topLeft: Radius.circular(14),
              topRight: Radius.circular(14),
              bottomLeft: Radius.circular(14),
              bottomRight: Radius.circular(4),
            ),
          ),
          child: Text(
            message.text,
            style: const TextStyle(color: Colors.white, fontSize: 13.5, height: 1.45),
          ),
        ),
      );
    }

    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: const BorderRadius.only(
          topLeft: Radius.circular(14),
          topRight: Radius.circular(14),
          bottomLeft: Radius.circular(4),
          bottomRight: Radius.circular(14),
        ),
        border: Border.all(color: C.line),
      ),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        if (message.guardrailApplied) ...[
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
          const SizedBox(height: 8),
        ],
        Text(
          message.text,
          style: const TextStyle(fontSize: 13.5, height: 1.5, color: C.text),
        ),
        if (message.suggestedAction != null && widget.onApplyAction != null) ...[
          const SizedBox(height: 12),
          Container(
            width: double.infinity,
            padding: const EdgeInsets.all(11),
            decoration: BoxDecoration(
              color: C.green.withValues(alpha: .06),
              borderRadius: BorderRadius.circular(10),
              border: Border.all(color: C.green.withValues(alpha: .22)),
            ),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Wrap(
                spacing: 8,
                runSpacing: 6,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  Eyebrow('AÇÃO SUGERIDA', color: C.green),
                  SimulatedBadge(),
                ],
              ),
              const SizedBox(height: 5),
              Text(
                '${message.suggestedAction!.originName} → ${message.suggestedAction!.destinationName} · '
                '${message.suggestedAction!.bedCount} leito(s) de ${BedTypes.label(message.suggestedAction!.bedType)}',
                style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13),
              ),
              const SizedBox(height: 8),
              SizedBox(
                width: double.infinity,
                child: FilledButton.icon(
                  key: const Key('apply_agent_action_button'),
                  onPressed: widget.onApplyAction,
                  icon: const Icon(Icons.play_arrow_rounded, size: 18),
                  label: const Text('Aplicar na simulação'),
                  style: FilledButton.styleFrom(
                    backgroundColor: C.orange,
                    padding: const EdgeInsets.symmetric(vertical: 10),
                    shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
                  ),
                ),
              ),
            ]),
          ),
        ],
        if (message.suggestedRegionSwitch != null && widget.onSwitchRegion != null) ...[
          const SizedBox(height: 10),
          Container(
            width: double.infinity,
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
            decoration: BoxDecoration(
              color: C.cream,
              borderRadius: BorderRadius.circular(10),
              border: Border.all(color: C.line),
            ),
            child: Row(children: [
              const Icon(Icons.swap_horiz_rounded, size: 17, color: C.green),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  'Trocar ambiente para CIR ${message.suggestedRegionSwitch!.regionId} · ${message.suggestedRegionSwitch!.name}',
                  style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600, color: C.text),
                ),
              ),
              const SizedBox(width: 8),
              OutlinedButton(
                key: const Key('switch_region_action_button'),
                onPressed: widget.onSwitchRegion,
                style: OutlinedButton.styleFrom(
                  foregroundColor: C.green,
                  side: const BorderSide(color: C.green),
                  padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                  minimumSize: const Size(0, 30),
                  tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                ),
                child: const Text('Trocar', style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700)),
              ),
            ]),
          ),
        ],
        if (message.toolsExecuted.isNotEmpty) ...[
          const SizedBox(height: 10),
          InkWell(
            key: const Key('toggle_tools_button'),
            onTap: () => setState(() => _toolsExpanded = !_toolsExpanded),
            borderRadius: BorderRadius.circular(6),
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 2),
              child: Row(mainAxisSize: MainAxisSize.min, children: [
                const Icon(Icons.fact_check_outlined, size: 13, color: C.muted),
                const SizedBox(width: 5),
                Text(
                  message.toolsExecuted.length == 1
                      ? '1 consulta oficial'
                      : '${message.toolsExecuted.length} consultas oficiais',
                  style: const TextStyle(fontSize: 11.5, fontWeight: FontWeight.w600, color: C.muted),
                ),
                const SizedBox(width: 2),
                Icon(
                  _toolsExpanded ? Icons.keyboard_arrow_up_rounded : Icons.keyboard_arrow_down_rounded,
                  size: 16,
                  color: C.muted,
                ),
              ]),
            ),
          ),
          if (_toolsExpanded) ...[
            const SizedBox(height: 6),
            for (final t in message.toolsExecuted)
              Container(
                width: double.infinity,
                margin: const EdgeInsets.only(bottom: 5),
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
        ],
        if (widget.showFollowUps && message.followUpSuggestions.isNotEmpty && widget.onFollowUpTap != null) ...[
          const SizedBox(height: 10),
          Wrap(
            spacing: 6,
            runSpacing: 6,
            children: [
              for (var i = 0; i < message.followUpSuggestions.length; i++)
                ActionChip(
                  key: Key('agent_followup_chip_$i'),
                  label: Text(
                    message.followUpSuggestions[i],
                    style: const TextStyle(fontSize: 11.5, color: C.green, fontWeight: FontWeight.w600),
                  ),
                  backgroundColor: C.green.withValues(alpha: .07),
                  side: BorderSide(color: C.green.withValues(alpha: .22)),
                  visualDensity: VisualDensity.compact,
                  onPressed: () => widget.onFollowUpTap!(message.followUpSuggestions[i]),
                ),
            ],
          ),
        ],
      ]),
    );
  }
}
