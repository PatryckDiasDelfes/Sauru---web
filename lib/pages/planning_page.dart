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
    final window = sim?.projectedWindow;
    final blockedByLimit = window != null
        ? !window.destinationBelowLimit
        : sim?.blockReason?.contains('RN-08') == true;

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

    final projectedBeds = window == null ? 0 : window.originBefore.demandBedDays ~/ window.originBefore.windowDays;
    final maxTransferable = math.max(s.transferBedCount, math.max(origin?.currentIndicator.totalBeds ?? 1, projectedBeds));
    final sliderValue = s.transferBedCount.clamp(1, maxTransferable).toDouble();
    final canSimulate = s.canRunSimulation;
    final canEditSimulation = canSimulate && !s.deciding && !s.resetting;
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
                subtitle: '${BedTypes.label(s.bedType)} · ${s.referenceMonthLabel}',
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
                      SelectOption(m.municipalityId, '${m.name} (${fmtOccupancy(m.currentIndicator.estimatedRate)})'),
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
              const Text('Leitos equivalentes a remanejar', style: TextStyle(color: C.muted, fontWeight: FontWeight.w600, fontSize: 12)),
              const Text('Cada leito equivale a um leito-dia por dia da janela projetada.', style: TextStyle(color: C.muted, fontSize: 12)),
              const SizedBox(height: 6),
              Row(children: [
                IconButton(
                  key: const Key('bed_count_decrease'),
                  onPressed: (canEditSimulation && s.transferBedCount > 1)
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
                  onPressed: (canEditSimulation && s.transferBedCount < maxTransferable)
                      ? () => s.setTransferBedCount(s.transferBedCount + 1)
                      : null,
                  icon: const Icon(Icons.add_circle_outline),
                  tooltip: 'Aumentar leitos',
                ),
              ]),
              if (maxTransferable > 1)
                Slider(
                  key: const Key('transfer_bed_slider'),
                  value: sliderValue,
                  min: 1,
                  max: maxTransferable.toDouble(),
                  divisions: maxTransferable - 1,
                  label: '${s.transferBedCount}',
                  onChanged: canEditSimulation
                      ? (value) => s.setTransferBedCount(value.round(), recalculate: false)
                      : null,
                  onChangeEnd: canEditSimulation ? (value) => s.setTransferBedCount(value.round()) : null,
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
                onPressed: (!canEditSimulation || s.simulating) ? null : () => s.runSimulation(),
              ),
            ]),
          ),
          right: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            if (!canSimulate)
              const EmptyPanel(
                title: 'Simulação "E se?" indisponível para este perfil',
                message: 'Solicite ao Gestor Regional a função "Simular transferência" para projetar cenários Antes vs. Depois.',
              )
            else if (s.simulating)
              const EmptyPanel(
                title: 'Calculando simulação',
                message: 'Aguarde o resultado para os parâmetros selecionados.',
              )
            else if (sim == null)
              EmptyPanel(
                title: s.destinationMunicipalityId == null
                    ? 'Selecione origem e destino distintos'
                    : 'Cenário aguardando cálculo',
                message: s.destinationMunicipalityId == null
                    ? 'Escolha um município receptor para comparar a ocupação antes e depois.'
                    : 'Solte o controle de quantidade ou use Recalcular simulação.',
              )
            else ...[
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
                        Text(
                          blockedByLimit
                              ? 'Transferência bloqueada pela RN-08 (Limite de 85% no destino)'
                              : 'Remanejamento bloqueado',
                          style: const TextStyle(fontWeight: FontWeight.w800, color: C.statusCritical),
                        ),
                        const SizedBox(height: 4),
                        Text(
                          sim.blockReason ?? 'O cenário está indisponível para aprovação.',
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
                              sim.feasible ? 'SIMULAÇÃO VIÁVEL (< 85%)' : 'SIMULAÇÃO BLOQUEADA',
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w800, letterSpacing: 0.8),
                            ),
                          ),
                        ]),
                      ),
                      const SimulatedBadge(),
                      SourceBadge(sim.source, dark: true),
                    ]),
                    if (window != null) ...[
                      const SizedBox(height: 12),
                      Text(
                        'Janela de ${fmtDatePtBr(window.originBefore.windowStart)} '
                        'a ${fmtDatePtBr(window.originBefore.windowEnd)} · '
                        '${fmtInt(window.transferredBedDays)} leitos-dia remanejados',
                        style: const TextStyle(fontWeight: FontWeight.w700),
                      ),
                    ],
                    if (window != null || sim.feasible) ...[
                      const SizedBox(height: 18),
                      LayoutBuilder(builder: (context, c) {
                        final transferLabel = sim.bedCount == 1 ? '1 leito' : '${sim.bedCount} leitos';
                        if (c.maxWidth < 460) {
                          return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                            _endpoint('O', 'ORIGEM', sim.originName, sim.originPressureBefore, sim.originPressureAfter),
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
                            _endpoint('D', 'DESTINO', sim.destinationName, sim.destinationPressureBefore, sim.destinationPressureAfter),
                          ]);
                        }
                        return Row(children: [
                          Expanded(child: _endpoint('O', 'ORIGEM', sim.originName, sim.originPressureBefore, sim.originPressureAfter)),
                          Padding(
                            padding: const EdgeInsets.symmetric(horizontal: 8),
                            child: Column(children: [
                              Text(fmtKm(sim.distanceKm), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 12)),
                              const Icon(Icons.arrow_forward, color: C.orange),
                              Text(transferLabel, style: const TextStyle(fontSize: 11, color: Colors.white70)),
                            ]),
                          ),
                          Expanded(child: _endpoint('D', 'DESTINO', sim.destinationName, sim.destinationPressureBefore, sim.destinationPressureAfter)),
                        ]);
                      }),
                    ],
                    if (window != null) ...[
                      const Divider(color: Colors.white24, height: 28),
                      Text(
                        window.originLeavesCritical
                            ? 'Origem sai da faixa crítica.'
                            : window.originAfter.status == OccupancyStatuses.critical
                                ? 'Origem segue na faixa crítica.'
                                : 'Origem fica fora da faixa crítica.',
                        style: const TextStyle(color: Colors.white70),
                      ),
                      Text(
                        window.destinationBelowLimit
                            ? 'Destino fica abaixo de 85%.'
                            : 'Destino atinge ou supera 85%.',
                        style: const TextStyle(color: Colors.white70),
                      ),
                    ],
                  ]),
                ),
              ),

              const SizedBox(height: 16),

              // Gráfico Antes vs. Depois com corte de 85% + Botões Aprovar / Recusar (RN-09)
              Panel(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  if (window != null || sim.feasible) ...[
                    BeforeAfterComparisonChart(simulation: sim),
                    const Divider(color: C.line, height: 28),
                  ],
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
                Text('Receptores elegíveis na janela (RN-07)', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
                Text('Até 3 opções em faixa Normal · maior fluxo médio primeiro', style: TextStyle(color: C.muted, fontSize: 12)),
              ],
            ),
            const SizedBox(height: 10),
            if (s.loadingSubView)
              const Text('Consultando receptores na janela projetada…', style: TextStyle(color: C.muted))
            else if (receivers.isEmpty)
              const EmptyPanel(
                title: 'Nenhum receptor em faixa Normal encontrado',
                message: 'A seleção exige projeção para a origem e destinos da mesma CIR em faixa Normal, com folga para ao menos um leito equivalente.',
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
    double? before,
    double? after,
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
              '${fmtProjectedPressure(before)} → ${fmtProjectedPressure(after)}',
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
    final pressure = fmtProjectedPressure(receiver.pressurePercent);
    final flowDetail = receiver.rankingReason ?? receiver.flowLabel;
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
                        RiskPill(receiver.pressureStatus),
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
                      '$pressure de pressão · folga de $safeBedsText',
                      style: const TextStyle(color: C.statusNormal, fontSize: 12, fontWeight: FontWeight.w700),
                    ),
                    Text(
                      flowDetail,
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
                      RiskPill(receiver.pressureStatus),
                    ]),
                    Text(
                      '$hospitalLine · $flowDetail',
                      style: const TextStyle(color: C.muted, fontSize: 12),
                    ),
                  ]),
                ),
                const SizedBox(width: 12),
                Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
                  Text(fmtKm(receiver.distanceKm), style: const TextStyle(fontWeight: FontWeight.w800)),
                  Text(
                    '$pressure · folga de $safeBedsText',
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
