import 'package:flutter/material.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/charts.dart';
import '../widgets/common.dart';

class CitiesPage extends StatelessWidget {
  const CitiesPage({super.key});

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final city = s.city;
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Padding(
        padding: const EdgeInsets.only(bottom: 20),
        child: Wrap(alignment: WrapAlignment.spaceBetween, crossAxisAlignment: WrapCrossAlignment.end, spacing: 16, runSpacing: 12, children: [
          Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
            const Eyebrow('DIAGNÓSTICO MUNICIPAL'),
            const SizedBox(height: 6),
            Row(mainAxisSize: MainAxisSize.min, children: [
              Text(city.name, style: Theme.of(context).textTheme.headlineMedium),
              const SizedBox(width: 12),
              RiskPill(city.risk),
            ]),
            Text('${city.region} • Indicadores demonstrativos • referência temporal não validada', style: const TextStyle(color: C.muted)),
          ]),
          Dropdown(value: s.selectedCity, options: [for (final c in cities) c.name], onChanged: s.setCity),
        ]),
      ),
      const Note(strong: 'Perfil construído com dados fictícios para demonstração.', text: 'Não utilizar para decisão clínica ou autorização de transferência.'),
      Panel(
        padding: const EdgeInsets.all(24),
        child: Wrap(spacing: 28, runSpacing: 20, crossAxisAlignment: WrapCrossAlignment.center, children: [
          PressureRing(city.pressure),
          ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 560),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Eyebrow('LEITURA EXECUTIVA', color: C.muted),
              const SizedBox(height: 6),
              Text('Pressão crescente sobre a rede municipal', style: Theme.of(context).textTheme.titleMedium?.copyWith(fontSize: 20)),
              const SizedBox(height: 6),
              const Text('A demanda estimada avança acima da capacidade operacional, impulsionada por síndromes respiratórias e ocupação elevada de leitos clínicos.',
                  style: TextStyle(color: C.muted, height: 1.45)),
              const SizedBox(height: 10),
              Wrap(spacing: 16, children: [_dot(C.orange, 'Capacidade em atenção'), _dot(C.amber, 'Tendência de alta')]),
            ]),
          ),
          PrimaryButton('Planejar resposta', onPressed: () => s.go(PageId.planning)),
        ]),
      ),
      const SizedBox(height: 16),
      ResponsiveGrid(minItemWidth: 240, children: [
        _Resource(Icons.bed_outlined, 'Leitos operacionais', '${city.beds}', '${city.occupancy}% ocupados'),
        _Resource(Icons.people_outline, 'Profissionais ativos', fmtInt(city.professionals), '+2,4% no trimestre'),
        _Resource(Icons.monitor_heart_outlined, 'Equipamentos críticos', '${city.equipment}', '7 em manutenção'),
        const _Resource(Icons.storage_outlined, 'Recursos previstos', r'R$ 18,4 mi', '82% executados'),
      ]),
      const SizedBox(height: 16),
      SplitRow(
        left: Panel(child: Column(children: [
          const PanelHead('Composição da demanda', subtitle: 'Atendimentos estimados por linha de cuidado'),
          for (final x in const [('Respiratória', .76, '126/sem'), ('Clínica geral', .61, '98/sem'), ('Urgência e trauma', .48, '72/sem'), ('Cardiovascular', .35, '51/sem')])
            Padding(
              padding: const EdgeInsets.only(bottom: 14),
              child: Row(children: [
                SizedBox(width: 130, child: Text(x.$1)),
                Expanded(child: Bar(x.$2)),
                SizedBox(width: 70, child: Text(x.$3, textAlign: TextAlign.right, style: const TextStyle(fontWeight: FontWeight.w700))),
              ]),
            ),
        ])),
        right: Panel(child: Column(children: [
          const PanelHead('Indicadores de capacidade', subtitle: 'Limites operacionais demonstrativos'),
          for (final x in const [('Leitos clínicos', '94%', 'Crítico'), ('UTI adulto', '82%', 'Atenção'), ('Escalas profissionais', '88%', 'Atenção'), ('Equipamentos', '74%', 'Estável')])
            Container(
              padding: const EdgeInsets.symmetric(vertical: 12),
              decoration: const BoxDecoration(border: Border(bottom: BorderSide(color: C.line))),
              child: Row(children: [
                Expanded(child: Text(x.$1)),
                Text(x.$2, style: const TextStyle(fontWeight: FontWeight.w800)),
                const SizedBox(width: 14),
                SizedBox(width: 80, child: Align(alignment: Alignment.centerRight, child: RiskPill(x.$3))),
              ]),
            ),
        ])),
      ),
    ]);
  }

  static Widget _dot(Color c, String t) => Row(mainAxisSize: MainAxisSize.min, children: [
        Icon(Icons.circle, size: 9, color: c), const SizedBox(width: 6), Text(t, style: const TextStyle(fontSize: 13)),
      ]);
}

class _Resource extends StatelessWidget {
  final IconData icon;
  final String label, value, foot;
  const _Resource(this.icon, this.label, this.value, this.foot);
  @override
  Widget build(BuildContext context) => Panel(
        child: Row(children: [
          Container(
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(color: C.green.withValues(alpha: .08), borderRadius: BorderRadius.circular(10)),
            child: Icon(icon, color: C.green),
          ),
          const SizedBox(width: 14),
          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(label, style: const TextStyle(color: C.muted, fontSize: 12)),
            Text(value, style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w800)),
            Text(foot, style: const TextStyle(color: C.green2, fontSize: 12)),
          ])),
        ]),
      );
}
