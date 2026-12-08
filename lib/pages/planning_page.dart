import 'dart:math' as math;
import 'package:flutter/material.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/common.dart';

class PlanningPage extends StatefulWidget {
  const PlanningPage({super.key});
  @override
  State<PlanningPage> createState() => _PlanningPageState();
}

class _PlanningPageState extends State<PlanningPage> {
  final constraints = {'Compatibilidade de atendimento': true, 'Capacidade de transporte sanitário': true, 'Margem mínima no destino': true};

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final city = s.city, dest = s.destinationCity;
    final others = cities.where((c) => c.name != s.selectedCity && c.name != s.destination).take(3).toList();
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      const PageHeading(eyebrow: 'PLANEJAMENTO OPERACIONAL', title: 'Simulação de redistribuição', subtitle: 'Compare alternativas territoriais antes de coordenar uma resposta.'),
      const Note(warning: true, strong: 'Apoio à decisão, não autorização.', text: 'As recomendações são simulações e não substituem regulação, avaliação clínica ou pactuação entre gestores.'),
      SplitRow(
        leftFlex: 2, rightFlex: 3, breakpoint: 1000,
        left: Panel(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          const PanelHead('Parâmetros do cenário', subtitle: 'Ajuste as premissas da simulação'),
          SizedBox(width: double.infinity, child: Dropdown(label: 'Município de origem', value: s.selectedCity, options: [for (final c in cities) c.name], onChanged: s.setCity)),
          const SizedBox(height: 14),
          SizedBox(width: double.infinity, child: Dropdown(label: 'Município de destino', value: s.destination,
              options: [for (final c in cities) if (c.name != s.selectedCity) c.name], onChanged: s.setDestination)),
          const SizedBox(height: 18),
          _range('Atendimentos a redistribuir', '${s.transfer.round()}/semana', s.transfer, 10, 90, s.setTransfer),
          _range('Prioridade para distância', '${s.distanceWeight.round()}%', s.distanceWeight, 20, 100, s.setDistanceWeight),
          const SizedBox(height: 6),
          const Text('Limitações consideradas', style: TextStyle(fontWeight: FontWeight.w700)),
          for (final k in constraints.keys)
            CheckboxListTile(
              value: constraints[k], dense: true, contentPadding: EdgeInsets.zero,
              controlAffinity: ListTileControlAffinity.leading, title: Text(k),
              onChanged: (v) => setState(() => constraints[k] = v ?? false),
            ),
          const SizedBox(height: 10),
          PrimaryButton('Recalcular cenário', full: true, onPressed: () => ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('Cenário recalculado (simulação demonstrativa).')))),
        ])),
        right: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Panel(
            color: C.green,
            child: DefaultTextStyle(
              style: const TextStyle(color: Colors.white),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Container(
                  padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                  decoration: BoxDecoration(color: C.orange, borderRadius: BorderRadius.circular(20)),
                  child: const Row(mainAxisSize: MainAxisSize.min, children: [
                    Icon(Icons.check, size: 14, color: Colors.white), SizedBox(width: 4),
                    Text('CENÁRIO RECOMENDADO', style: TextStyle(fontSize: 11, fontWeight: FontWeight.w800, letterSpacing: 1)),
                  ]),
                ),
                const SizedBox(height: 20),
                Row(children: [
                  Expanded(child: _endpoint('O', 'ORIGEM', city)),
                  Column(children: [
                    Text('${(city.pressure - dest.pressure).abs() + 65} km', style: const TextStyle(fontWeight: FontWeight.w700)),
                    const Icon(Icons.arrow_forward, color: C.orange),
                  ]),
                  const SizedBox(width: 12),
                  Expanded(child: _endpoint('D', 'DESTINO', dest)),
                ]),
                const Divider(color: Colors.white24, height: 32),
                Row(children: [
                  _impact('VOLUME', '${s.transfer.round()}', '/sem'),
                  _impact('NOVA PRESSÃO NA ORIGEM', '${math.max(45, city.pressure - s.improvement)}', '/100'),
                  _impact('MARGEM NO DESTINO', '${math.max(8, 31 - (s.transfer / 5).round())}', '%'),
                ]),
                const SizedBox(height: 18),
                const Text('Por que este cenário?', style: TextStyle(fontWeight: FontWeight.w700)),
                const SizedBox(height: 6),
                const Text(
                  'Combina compatibilidade assistencial, capacidade simulada disponível e distância operacional aceitável. A redistribuição reduz a pressão projetada sem ultrapassar a margem de segurança definida no destino.',
                  style: TextStyle(color: Colors.white70, height: 1.45),
                ),
              ]),
            ),
          ),
          const SizedBox(height: 20),
          const Row(children: [
            Text('Cenários comparativos', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
            Spacer(),
            Text('Ordenados por viabilidade', style: TextStyle(color: C.muted, fontSize: 12)),
          ]),
          const SizedBox(height: 10),
          for (var i = 0; i < others.length; i++)
            Padding(
              padding: const EdgeInsets.only(bottom: 10),
              child: Material(
                color: Colors.white,
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14), side: const BorderSide(color: C.line)),
                child: InkWell(
                  borderRadius: BorderRadius.circular(14),
                  onTap: () => s.setDestination(others[i].name),
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Row(children: [
                      Text('0${i + 2}', style: const TextStyle(color: C.muted, fontWeight: FontWeight.w800)),
                      const SizedBox(width: 14),
                      Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text(others[i].name, style: const TextStyle(fontWeight: FontWeight.w700)),
                        Text(others[i].region, style: const TextStyle(color: C.muted, fontSize: 12)),
                      ])),
                      _kv('DISTÂNCIA', '${75 + i * 34} km'),
                      const SizedBox(width: 18),
                      _kv('VIABILIDADE', '${82 - i * 9}%'),
                      const Icon(Icons.chevron_right, color: C.muted),
                    ]),
                  ),
                ),
              ),
            ),
        ]),
      ),
    ]);
  }

  Widget _range(String l, String v, double val, double min, double max, ValueChanged<double> on) => Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [Text(l, style: const TextStyle(color: C.muted)), const Spacer(), Text(v, style: const TextStyle(fontWeight: FontWeight.w700))]),
        Slider(value: val, min: min, max: max, onChanged: on),
      ]);

  Widget _endpoint(String letter, String label, City c) => Row(children: [
        CircleAvatar(radius: 16, backgroundColor: Colors.white12, child: Text(letter, style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w800))),
        const SizedBox(width: 10),
        Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(label, style: const TextStyle(fontSize: 10, color: Colors.white60, letterSpacing: 1.2)),
          Text(c.name, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16)),
          Text('${c.pressure}/100 pressão', style: const TextStyle(fontSize: 12, color: Colors.white60)),
        ])),
      ]);

  Widget _impact(String l, String v, String u) => Expanded(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(l, style: const TextStyle(fontSize: 10, color: Colors.white60, letterSpacing: 1)),
          const SizedBox(height: 4),
          Text.rich(TextSpan(children: [
            TextSpan(text: v, style: const TextStyle(fontSize: 24, fontWeight: FontWeight.w800)),
            TextSpan(text: u, style: const TextStyle(color: Colors.white60)),
          ])),
        ]),
      );

  Widget _kv(String k, String v) => Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
        Text(k, style: const TextStyle(fontSize: 10, color: C.muted, letterSpacing: 1)),
        Text(v, style: const TextStyle(fontWeight: FontWeight.w700)),
      ]);
}
