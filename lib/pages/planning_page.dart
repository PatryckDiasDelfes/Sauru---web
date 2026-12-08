import 'package:flutter/material.dart';

import '../application/planning/allocation_service.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/common.dart';

class PlanningPage extends StatelessWidget {
  const PlanningPage({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final scenario = state.selectedScenario;
    final candidates = state.allocationScenarios;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const PageHeading(
          eyebrow: 'PLANEJAMENTO OPERACIONAL',
          title: 'Simulação de redistribuição',
          subtitle: 'Compare alternativas matemáticas antes de iniciar uma avaliação operacional.',
        ),
        const Note(
          warning: true,
          strong: 'Simulação demonstrativa.',
          text: 'Os dados são fictícios. O resultado não confirma leitos livres, compatibilidade clínica, transporte, regulação ou autorização de transferência.',
        ),
        SplitRow(
          leftFlex: 2,
          rightFlex: 3,
          breakpoint: 1000,
          left: Panel(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const PanelHead('Parâmetros do cenário', subtitle: 'As alterações recalculam os resultados automaticamente.'),
                SizedBox(
                  width: double.infinity,
                  child: Dropdown(
                    label: 'Município de origem',
                    value: state.selectedCity,
                    options: [for (final city in cities) city.name],
                    onChanged: state.setCity,
                  ),
                ),
                const SizedBox(height: 14),
                SizedBox(
                  width: double.infinity,
                  child: Dropdown(
                    label: 'Município de destino',
                    value: state.destination,
                    options: [for (final city in cities) if (city.name != state.selectedCity) city.name],
                    onChanged: state.setDestination,
                  ),
                ),
                const SizedBox(height: 18),
                _RangeControl(
                  label: 'Volume solicitado',
                  value: state.transfer,
                  valueLabel: '${state.transfer.round()} atendimentos/semana',
                  min: 0,
                  max: 100,
                  onChanged: state.setTransfer,
                ),
                _RangeControl(
                  label: 'Distância máxima',
                  value: state.maxDistanceKm,
                  valueLabel: '${state.maxDistanceKm.round()} km',
                  min: 50,
                  max: 500,
                  onChanged: state.setMaxDistance,
                ),
                const SizedBox(height: 8),
                const Text('Restrições do cenário', style: TextStyle(fontWeight: FontWeight.w700)),
                CheckboxListTile(
                  value: state.respectCapacity,
                  dense: true,
                  contentPadding: EdgeInsets.zero,
                  controlAffinity: ListTileControlAffinity.leading,
                  title: const Text('Respeitar excedente de capacidade'),
                  onChanged: (value) => state.setRespectCapacity(value ?? false),
                ),
                CheckboxListTile(
                  value: state.keepSafetyReserve,
                  dense: true,
                  contentPadding: EdgeInsets.zero,
                  controlAffinity: ListTileControlAffinity.leading,
                  title: const Text('Manter reserva operacional de 20%'),
                  onChanged: (value) => state.setSafetyReserve(value ?? false),
                ),
                const SizedBox(height: 8),
                Text(
                  'A compatibilidade clínica e a capacidade de transporte não estão presentes nos dados demonstrativos e precisam ser verificadas externamente.',
                  style: Theme.of(context).textTheme.bodySmall,
                ),
              ],
            ),
          ),
          right: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              if (scenario == null)
                const Panel(child: Text('Não há municípios candidatos para esta simulação.'))
              else
                _ScenarioSummary(scenario: scenario, origin: state.city),
              const SizedBox(height: 16),
              Panel(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const PanelHead('Alternativas avaliadas', subtitle: 'Ordenadas por viabilidade matemática e pontuação de proximidade/capacidade.'),
                    for (final item in candidates)
                      _CandidateRow(
                        scenario: item,
                        selected: item.destination.name == state.destination,
                        onTap: () => state.setDestination(item.destination.name),
                      ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ],
    );
  }
}

class _ScenarioSummary extends StatelessWidget {
  const _ScenarioSummary({required this.scenario, required this.origin});
  final AllocationScenario scenario;
  final City origin;

  @override
  Widget build(BuildContext context) {
    final statusColor = scenario.feasible ? C.green : C.orange;
    return Panel(
      color: C.green,
      child: DefaultTextStyle(
        style: const TextStyle(color: Colors.white),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Icon(scenario.feasible ? Icons.check_circle_outline : Icons.warning_amber_rounded, color: C.orange),
                const SizedBox(width: 8),
                Expanded(
                  child: Text(
                    scenario.feasible ? 'CENÁRIO MATEMATICAMENTE VIÁVEL' : 'CENÁRIO COM RESTRIÇÕES',
                    style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w800, letterSpacing: .8),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 18),
            Row(
              children: [
                Expanded(child: _Endpoint(label: 'ORIGEM', city: origin)),
                const Icon(Icons.arrow_forward, color: C.orange),
                const SizedBox(width: 10),
                Expanded(child: _Endpoint(label: 'DESTINO', city: scenario.destination)),
              ],
            ),
            const Divider(color: Colors.white24, height: 30),
            Wrap(
              spacing: 22,
              runSpacing: 14,
              children: [
                _Impact(label: 'VOLUME CALCULADO', value: '${scenario.proposedTransfer}', unit: '/sem'),
                _Impact(label: 'DISTÂNCIA', value: scenario.distanceKm.isFinite ? scenario.distanceKm.toStringAsFixed(0) : '—', unit: ' km'),
                _Impact(label: 'CAPACIDADE LIVRE SIMULADA', value: '${scenario.availableCapacity}', unit: '/sem'),
              ],
            ),
            const SizedBox(height: 18),
            const Text('Critérios e limitações', style: TextStyle(fontWeight: FontWeight.w700)),
            const SizedBox(height: 8),
            for (final reason in scenario.reasons)
              Padding(
                padding: const EdgeInsets.only(bottom: 5),
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text('•  ', style: TextStyle(color: C.orange)),
                    Expanded(child: Text(reason, style: const TextStyle(color: Colors.white70, height: 1.35, fontSize: 12))),
                  ],
                ),
              ),
            const SizedBox(height: 8),
            Text(
              'Pontuação comparativa: ${scenario.score.toStringAsFixed(0)}/100. Não é probabilidade de sucesso.',
              style: TextStyle(color: statusColor == C.green ? Colors.white70 : Colors.white, fontSize: 12),
            ),
          ],
        ),
      ),
    );
  }
}

class _CandidateRow extends StatelessWidget {
  const _CandidateRow({required this.scenario, required this.selected, required this.onTap});
  final AllocationScenario scenario;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 8),
        child: Material(
          color: selected ? C.green.withValues(alpha: .06) : Colors.white,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(12),
            side: BorderSide(color: selected ? C.green : C.line),
          ),
          child: InkWell(
            borderRadius: BorderRadius.circular(12),
            onTap: onTap,
            child: Padding(
              padding: const EdgeInsets.all(12),
              child: Row(
                children: [
                  Icon(
                    scenario.feasible ? Icons.check_circle_outline : Icons.block_outlined,
                    color: scenario.feasible ? C.green : C.orange,
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(scenario.destination.name, style: const TextStyle(fontWeight: FontWeight.w700)),
                        Text(
                          '${scenario.distanceKm.toStringAsFixed(0)} km • ${scenario.proposedTransfer} atendimentos simulados',
                          style: const TextStyle(color: C.muted, fontSize: 12),
                        ),
                      ],
                    ),
                  ),
                  Text('${scenario.score.toStringAsFixed(0)} pts', style: const TextStyle(fontWeight: FontWeight.w700)),
                ],
              ),
            ),
          ),
        ),
      );
}

class _RangeControl extends StatelessWidget {
  const _RangeControl({
    required this.label,
    required this.value,
    required this.valueLabel,
    required this.min,
    required this.max,
    required this.onChanged,
  });

  final String label;
  final double value;
  final String valueLabel;
  final double min;
  final double max;
  final ValueChanged<double> onChanged;

  @override
  Widget build(BuildContext context) => Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(child: Text(label, style: const TextStyle(color: C.muted))),
              Text(valueLabel, style: const TextStyle(fontWeight: FontWeight.w700)),
            ],
          ),
          Slider(value: value.clamp(min, max).toDouble(), min: min, max: max, onChanged: onChanged),
        ],
      );
}

class _Endpoint extends StatelessWidget {
  const _Endpoint({required this.label, required this.city});
  final String label;
  final City city;

  @override
  Widget build(BuildContext context) => Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(label, style: const TextStyle(fontSize: 10, color: Colors.white60, letterSpacing: 1.2)),
          Text(city.name, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16)),
          Text('${city.pressure}/100 índice demonstrativo', style: const TextStyle(fontSize: 11, color: Colors.white60)),
        ],
      );
}

class _Impact extends StatelessWidget {
  const _Impact({required this.label, required this.value, required this.unit});
  final String label;
  final String value;
  final String unit;

  @override
  Widget build(BuildContext context) => Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(label, style: const TextStyle(fontSize: 9, color: Colors.white60, letterSpacing: .8)),
          const SizedBox(height: 4),
          Text.rich(TextSpan(children: [
            TextSpan(text: value, style: const TextStyle(fontSize: 23, fontWeight: FontWeight.w800)),
            TextSpan(text: unit, style: const TextStyle(color: Colors.white60, fontSize: 11)),
          ])),
        ],
      );
}
