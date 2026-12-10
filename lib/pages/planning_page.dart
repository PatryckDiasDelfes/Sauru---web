import 'dart:math' as math;
import 'package:flutter/material.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/charts.dart';
import '../widgets/common.dart';

class PlanningPage extends StatefulWidget {
  const PlanningPage({super.key});
  @override
  State<PlanningPage> createState() => _PlanningPageState();
}

class _PlanningPageState extends State<PlanningPage> {
  final _noteController = TextEditingController();

  @override
  void dispose() {
    _noteController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final origin = s.selectedMunicipality;
    final municipalities = s.municipalities;
    final receivers = s.receivers;
    final sim = s.simulation;

    final destinationOptions = <SelectOption>[];
    final seenIds = <String>{};
    for (final r in receivers) {
      if (r.municipalityId != origin?.municipalityId && seenIds.add(r.municipalityId)) {
        destinationOptions.add(SelectOption(r.municipalityId, '${r.municipalityName} (${fmtKm(r.distanceKm)})'));
      }
    }
    for (final m in municipalities) {
      if (m.municipalityId != origin?.municipalityId && seenIds.add(m.municipalityId)) {
        destinationOptions.add(SelectOption(m.municipalityId, m.name));
      }
    }

    final maxTransferable = math.max(1, origin?.currentIndicator.occupiedBeds ?? 10);
    final sliderValue = s.transferBedCount.clamp(1, maxTransferable).toDouble();
    final canSimulate = s.canRunSimulation;
    final canApprove = s.canApproveTransfer;
    final canReject = s.canRejectTransfer;
    final canDecide = canApprove || canReject;

    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      PageHeading(
        eyebrow: 'PLANEJAMENTO OPERACIONAL (RN-07 · RN-08 · RN-09)',
        title: 'Simulação de redistribuição',
        subtitle: 'Simule a transferência preventiva de leitos e compare a ocupação Antes vs. Depois antes de decidir.',
        trailing: Wrap(spacing: 8, runSpacing: 8, children: [
          const SimulatedBadge(),
          const SourceBadge('CNES + SIH/SUS + IBGE'),
          if (s.canUseAssistant)
            GhostButton(
              'Consultar Assistente IA',
              icon: Icons.auto_awesome,
              onPressed: () => Scaffold.maybeOf(context)?.openEndDrawer(),
            ),
        ]),
      ),
      if (!canSimulate)
        const Note(
          key: Key('planning_simulation_permission_notice'),
          warning: true,
          strong: 'Modo somente leitura.',
          text: 'Seu perfil visualiza os municípios receptores viáveis, mas não possui permissão para executar simulações de transferência (simulation.run).',
        )
      else
        const Note(
          warning: true,
          strong: 'Apoio à decisão, não autorização clínica (RN-09 · RN-10).',
          text: 'As projeções abaixo são marcadas como "Simulado". A ocupação só é atualizada mediante clique explícito em Aprovar transferência.',
        ),
      if (origin == null)
        const EmptyPanel(
          title: 'Nenhum município disponível para simulação',
          message: 'Selecione uma Região de Saúde com hospitais ativos no tipo de leito selecionado.',
        )
      else
        SplitRow(
          leftFlex: 2,
          rightFlex: 3,
          breakpoint: 1000,
          left: Panel(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              PanelHead(
                'Parâmetros da simulação',
                subtitle: '${BedTypes.label(s.bedType)} · ${fmtMonthLabel(s.referenceMonth)}',
              ),
              SizedBox(
                width: double.infinity,
                child: SelectDropdown(
                  dropdownKey: const Key('planning_origin_selector'),
                  label: 'Município de origem',
                  expand: true,
                  value: origin.municipalityId,
                  options: [
                    for (final m in municipalities)
                      SelectOption(m.municipalityId, '${m.name} (${fmtPercent(m.currentIndicator.occupancyRate)})'),
                  ],
                  onChanged: s.selectPlanningOrigin,
                ),
              ),
              const SizedBox(height: 14),
              SizedBox(
                width: double.infinity,
                child: SelectDropdown(
                  dropdownKey: const Key('planning_destination_selector'),
                  label: 'Município de destino',
                  expand: true,
                  value: s.destinationMunicipalityId,
                  options: destinationOptions,
                  onChanged: s.selectPlanningDestination,
                ),
              ),
              const SizedBox(height: 18),
              const Text('Leitos a transferir', style: TextStyle(color: C.muted, fontWeight: FontWeight.w600, fontSize: 12)),
              const SizedBox(height: 6),
              Row(children: [
                IconButton(
                  key: const Key('bed_count_decrease'),
                  onPressed: (canSimulate && s.transferBedCount > 1)
                      ? () => s.setTransferBedCount(s.transferBedCount - 1)
                      : null,
                  icon: const Icon(Icons.remove_circle_outline),
                  tooltip: 'Reduzir leitos',
                ),
                Expanded(
                  child: Center(
                    child: Text(
                      '${s.transferBedCount} leito(s)',
                      key: const Key('bed_count_value'),
                      style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16),
                    ),
                  ),
                ),
                IconButton(
                  key: const Key('bed_count_increase'),
                  onPressed: (canSimulate && s.transferBedCount < maxTransferable)
                      ? () => s.setTransferBedCount(s.transferBedCount + 1)
                      : null,
                  icon: const Icon(Icons.add_circle_outline),
                  tooltip: 'Aumentar leitos',
                ),
              ]),
              if (maxTransferable > 1)
                Slider(
                  value: sliderValue,
                  min: 1,
                  max: maxTransferable.toDouble(),
                  divisions: maxTransferable - 1,
                  label: '${s.transferBedCount}',
                  onChanged: canSimulate ? (v) => s.setTransferBedCount(v.round()) : null,
                ),
              if (canDecide) ...[
                const SizedBox(height: 10),
                TextField(
                  controller: _noteController,
                  maxLines: 2,
                  decoration: InputDecoration(
                    labelText: 'Observação do gestor (opcional)',
                    hintText: 'Ex.: Pactuação preventiva via central de regulação',
                    border: OutlineInputBorder(borderRadius: BorderRadius.circular(10)),
                  ),
                ),
              ],
              const SizedBox(height: 14),
              PrimaryButton(
                'Recalcular simulação',
                full: true,
                icon: Icons.refresh_rounded,
                onPressed: (!canSimulate || s.simulating) ? null : () => s.runSimulation(),
              ),
            ]),
          ),
          right: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            if (!canSimulate)
              const EmptyPanel(
                title: 'Simulação "E se?" indisponível para este perfil',
                message: 'Solicite ao Gestor Regional a função "Simular transferência" para projetar cenários Antes vs. Depois.',
              )
            else if (sim == null)
              const EmptyPanel(
                title: 'Selecione origem e destino distintos',
                message: 'Escolha um município receptor na lista abaixo para comparar Antes vs. Depois.',
              )
            else ...[
              // Alerta claro de bloqueio RN-08 quando destino >= 85%
              if (!sim.feasible)
                Container(
                  key: const Key('rn08_block_banner'),
                  margin: const EdgeInsets.only(bottom: 16),
                  padding: const EdgeInsets.all(16),
                  decoration: BoxDecoration(
                    color: C.statusCritical.withValues(alpha: .10),
                    borderRadius: BorderRadius.circular(14),
                    border: Border.all(color: C.statusCritical, width: 1.5),
                  ),
                  child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    const Icon(Icons.block_rounded, color: C.statusCritical, size: 22),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        const Text(
                          'Transferência bloqueada pela RN-08 (Limite de 85% no destino)',
                          style: TextStyle(fontWeight: FontWeight.w800, color: C.statusCritical),
                        ),
                        const SizedBox(height: 4),
                        Text(
                          sim.blockReason ??
                              'O município de destino atingiria ou ultrapassaria 85,0% de ocupação após receber os pacientes.',
                          style: const TextStyle(color: C.text, height: 1.4),
                        ),
                      ]),
                    ),
                  ]),
                ),

              // Resumo executivo da simulação
              Panel(
                color: C.green,
                child: DefaultTextStyle(
                  style: const TextStyle(color: Colors.white),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Wrap(spacing: 8, runSpacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: [
                      Container(
                        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                        decoration: BoxDecoration(
                          color: sim.feasible ? C.statusNormal : C.statusCritical,
                          borderRadius: BorderRadius.circular(20),
                        ),
                        child: Row(mainAxisSize: MainAxisSize.min, children: [
                          Icon(sim.feasible ? Icons.check : Icons.block, size: 14, color: Colors.white),
                          const SizedBox(width: 4),
                          Flexible(
                            child: Text(
                              sim.feasible ? 'SIMULAÇÃO VIÁVEL (< 85%)' : 'BLOQUEADO (RN-08)',
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w800, letterSpacing: 0.8),
                            ),
                          ),
                        ]),
                      ),
                      const SimulatedBadge(),
                      SourceBadge(sim.source, dark: true),
                    ]),
                    const SizedBox(height: 18),
                    LayoutBuilder(builder: (context, c) {
                      final transferLabel = '${sim.bedCount == 1 ? '1 leito' : '${sim.bedCount} leitos'}';
                      if (c.maxWidth < 460) {
                        return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                          _endpoint('O', 'ORIGEM', sim.originName, sim.originBefore, sim.originAfter),
                          Padding(
                            padding: const EdgeInsets.symmetric(vertical: 10),
                            child: Row(mainAxisAlignment: MainAxisAlignment.center, children: [
                              Container(
                                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                                decoration: BoxDecoration(
                                  color: Colors.white12,
                                  borderRadius: BorderRadius.circular(20),
                                ),
                                child: Row(mainAxisSize: MainAxisSize.min, children: [
                                  const Icon(Icons.arrow_downward_rounded, color: C.orange, size: 15),
                                  const SizedBox(width: 6),
                                  Text(
                                    '${fmtKm(sim.distanceKm)} · $transferLabel',
                                    style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 12),
                                  ),
                                ]),
                              ),
                            ]),
                          ),
                          _endpoint('D', 'DESTINO', sim.destinationName, sim.destinationBefore, sim.destinationAfter),
                        ]);
                      }
                      return Row(children: [
                        Expanded(child: _endpoint('O', 'ORIGEM', sim.originName, sim.originBefore, sim.originAfter)),
                        Padding(
                          padding: const EdgeInsets.symmetric(horizontal: 8),
                          child: Column(children: [
                            Text(fmtKm(sim.distanceKm), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 12)),
                            const Icon(Icons.arrow_forward, color: C.orange),
                            Text(transferLabel, style: const TextStyle(fontSize: 11, color: Colors.white70)),
                          ]),
                        ),
                        Expanded(child: _endpoint('D', 'DESTINO', sim.destinationName, sim.destinationBefore, sim.destinationAfter)),
                      ]);
                    }),
                    const Divider(color: Colors.white24, height: 28),
                    Text(sim.rationale, style: const TextStyle(color: Colors.white70, height: 1.45)),
                  ]),
                ),
              ),

              const SizedBox(height: 16),

              // Gráfico Antes vs. Depois com corte de 85% + Botões Aprovar / Recusar (RN-09)
              Panel(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  BeforeAfterComparisonChart(simulation: sim),
                  const Divider(color: C.line, height: 28),
                  if (canDecide)
                    Wrap(spacing: 12, runSpacing: 10, crossAxisAlignment: WrapCrossAlignment.center, children: [
                      if (canApprove)
                        FilledButton.icon(
                          key: const Key('approve_transfer_button'),
                          onPressed: (sim.feasible && !s.deciding)
                              ? () => s.submitDecision('approved', note: _noteController.text)
                              : null,
                          icon: const Icon(Icons.check_circle_outline, size: 18),
                          label: const Text('Aprovar transferência'),
                          style: FilledButton.styleFrom(
                            backgroundColor: C.statusNormal,
                            padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 14),
                            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
                          ),
                        ),
                      if (canReject)
                        OutlinedButton.icon(
                          key: const Key('reject_transfer_button'),
                          onPressed: !s.deciding
                              ? () => s.submitDecision('rejected', note: _noteController.text)
                              : null,
                          icon: const Icon(Icons.close_rounded, size: 18),
                          label: const Text('Recusar'),
                          style: OutlinedButton.styleFrom(
                            foregroundColor: C.statusCritical,
                            side: BorderSide(color: C.statusCritical.withValues(alpha: .5)),
                            padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 14),
                            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
                          ),
                        ),
                      const SimulatedBadge(label: 'Decisão RN-09 · Simulado'),
                    ]),
                  if (!canApprove || !canReject) ...[
                    if (canDecide) const SizedBox(height: 12),
                    Note(
                      key: const Key('planning_decision_permission_notice'),
                      warning: true,
                      strong: 'Permissão restrita para decisão (RN-09).',
                      text: !canDecide
                          ? 'Sua conta permite simular cenários Antes vs. Depois, mas não possui permissão para aprovar ou recusar transferências. Solicite liberação ao Gestor Regional.'
                          : (!canApprove
                              ? 'Sua conta não possui permissão para aprovar transferências preventivas (transfer.approve).'
                              : 'Sua conta não possui permissão para recusar sugestões de transferência (transfer.reject).'),
                    ),
                  ],
                ]),
              ),
            ],

            const SizedBox(height: 20),

            // RN-07: Lista de até 3 receptores viáveis da mesma CIR em faixa Normal
            const Wrap(
              spacing: 12,
              runSpacing: 4,
              alignment: WrapAlignment.spaceBetween,
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                Text('Receptores viáveis na mesma CIR (RN-07)', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
                Text('Até 3 opções em faixa Normal · por distância', style: TextStyle(color: C.muted, fontSize: 12)),
              ],
            ),
            const SizedBox(height: 10),
            if (receivers.isEmpty)
              const EmptyPanel(
                title: 'Nenhum receptor em faixa Normal encontrado',
                message: 'Não há outros municípios com status Normal (< 75%) e mesmo tipo de leito nesta Região de Saúde.',
              )
            else
              for (var i = 0; i < receivers.length; i++)
                _ReceiverCard(
                  rank: i + 1,
                  receiver: receivers[i],
                  selected: receivers[i].municipalityId == s.destinationMunicipalityId,
                  onTap: () => s.selectPlanningDestination(receivers[i].municipalityId),
                ),
          ]),
        ),
    ]);
  }

  Widget _endpoint(
    String letter,
    String label,
    String name,
    BedOccupancyIndicator before,
    BedOccupancyIndicator after,
  ) =>
      Row(children: [
        CircleAvatar(
          radius: 16,
          backgroundColor: Colors.white12,
          child: Text(letter, style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w800)),
        ),
        const SizedBox(width: 10),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(label, style: const TextStyle(fontSize: 10, color: Colors.white60, letterSpacing: 1.2)),
            Text(name, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 15)),
            Text(
              '${fmtPercent(before.occupancyRate)} → ${fmtPercent(after.occupancyRate)}',
              style: const TextStyle(fontSize: 12, color: Colors.white70, fontWeight: FontWeight.w600),
            ),
          ]),
        ),
      ]);
}

class _ReceiverCard extends StatelessWidget {
  final int rank;
  final ReceiverMunicipality receiver;
  final bool selected;
  final VoidCallback onTap;

  const _ReceiverCard({
    required this.rank,
    required this.receiver,
    required this.selected,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    final ind = receiver.currentIndicator;
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: Material(
        color: selected ? C.green.withValues(alpha: .05) : Colors.white,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(14),
          side: BorderSide(color: selected ? C.green : C.line, width: selected ? 1.5 : 1),
        ),
        child: InkWell(
          borderRadius: BorderRadius.circular(14),
          onTap: onTap,
          child: Padding(
            padding: const EdgeInsets.all(14),
            child: LayoutBuilder(builder: (context, c) {
              final safeBedsText = receiver.safeReceptionCapacity == 1
                  ? '1\u00A0leito'
                  : '${receiver.safeReceptionCapacity}\u00A0leitos';
              final hospitalLine = '${receiver.hospitalName ?? 'Rede hospitalar SUS'}'
                  '${receiver.hospitalCnes != null ? ' (CNES ${receiver.hospitalCnes})' : ''}';
              if (c.maxWidth < 480) {
                return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(children: [
                    Text('0$rank', style: const TextStyle(color: C.muted, fontWeight: FontWeight.w800)),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Wrap(spacing: 8, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                        Text(receiver.municipalityName, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                        RiskPill(ind.status),
                      ]),
                    ),
                    Text(fmtKm(receiver.distanceKm), style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 13)),
                    const SizedBox(width: 4),
                    const Icon(Icons.chevron_right, color: C.muted, size: 18),
                  ]),
                  const SizedBox(height: 6),
                  Text(hospitalLine, style: const TextStyle(color: C.muted, fontSize: 12, height: 1.35)),
                  const SizedBox(height: 6),
                  Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
                    Text(
                      '${fmtPercent(ind.occupancyRate)} · folga segura: $safeBedsText',
                      style: const TextStyle(color: C.statusNormal, fontSize: 12, fontWeight: FontWeight.w700),
                    ),
                    Text(
                      'Fluxo histórico: ${receiver.historicalMonthlyFlow}/mês',
                      style: const TextStyle(color: C.muted, fontSize: 12),
                    ),
                  ]),
                ]);
              }
              return Row(children: [
                Text('0$rank', style: const TextStyle(color: C.muted, fontWeight: FontWeight.w800)),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Wrap(spacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: [
                      Text(receiver.municipalityName, style: const TextStyle(fontWeight: FontWeight.w700)),
                      RiskPill(ind.status),
                    ]),
                    Text(
                      '$hospitalLine · Fluxo histórico: ${receiver.historicalMonthlyFlow}/mês',
                      style: const TextStyle(color: C.muted, fontSize: 12),
                    ),
                  ]),
                ),
                const SizedBox(width: 12),
                Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
                  Text(fmtKm(receiver.distanceKm), style: const TextStyle(fontWeight: FontWeight.w800)),
                  Text(
                    '${fmtPercent(ind.occupancyRate)} · folga: $safeBedsText',
                    style: const TextStyle(color: C.statusNormal, fontSize: 12, fontWeight: FontWeight.w600),
                  ),
                ]),
                const SizedBox(width: 6),
                const Icon(Icons.chevron_right, color: C.muted),
              ]);
            }),
          ),
        ),
      ),
    );
  }
}
