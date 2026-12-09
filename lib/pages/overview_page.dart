import 'package:flutter/material.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/charts.dart';
import '../widgets/common.dart';

class OverviewPage extends StatelessWidget {
  const OverviewPage({super.key});

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      PageHeading(
        eyebrow: 'CENTRO DE INTELIGÊNCIA ESTADUAL',
        title: 'Visão geral da rede',
        subtitle: 'Leitura integrada da pressão assistencial e da capacidade territorial.',
        trailing: Wrap(spacing: 12, crossAxisAlignment: WrapCrossAlignment.center, children: [
          const Row(mainAxisSize: MainAxisSize.min, children: [
            Icon(Icons.circle, size: 9, color: Color(0xFF3BA55C)), SizedBox(width: 6),
            Text('Atualizado há 18 min', style: TextStyle(color: C.muted, fontSize: 13)),
          ]),
          const GhostButton('Exportar síntese'),
        ]),
      ),
      const Note(strong: 'Ambiente demonstrativo.', text: 'Todos os valores e projeções desta interface são fictícios e não representam dados reais do SUS.'),
      LinkButton('Consultar base local do SUS →', () => s.go(PageId.data)),
      const ResponsiveGrid(minItemWidth: 250, children: [
        _Metric('Pressão assistencial', Icons.monitor_heart_outlined, '68', '/100', '↑ 6,2%', 'vs. período anterior', C.orange, true),
        _Metric('Municípios em risco', Icons.warning_amber_rounded, '14', ' de 295', '3 novos', 'nas últimas 48h', C.orange, true),
        _Metric('Ocupação estimada', Icons.bed_outlined, '82,4', '%', '+1,8 p.p.', 'em 30 dias', C.muted, false),
        _Metric('Alertas ativos', Icons.notifications_none, '23', ' alertas', '7 críticos', 'requerem análise', C.green2, true),
      ]),
      const SizedBox(height: 16),
      SplitRow(
        leftFlex: 3, rightFlex: 2,
        left: Panel(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          PanelHead('Demanda projetada × capacidade', subtitle: '${s.disease} • Rede estadual',
              trailing: Dropdown(value: s.disease, options: diseases, onChanged: s.setDisease)),
          CapacityChart(disease: s.disease),
          const SizedBox(height: 12),
          Wrap(spacing: 16, crossAxisAlignment: WrapCrossAlignment.center, children: [
            _leg(C.orange, 'Demanda estimada'),
            _leg(const Color(0xFF8C9991), 'Capacidade operacional'),
            LinkButton('Analisar previsão →', () => s.go(PageId.forecasts)),
          ]),
        ])),
        right: Panel(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          PanelHead('Municípios sob pressão', subtitle: 'Priorizados pelo índice composto', trailing: LinkButton('Ver mapa', () => s.go(PageId.map))),
          for (var i = 0; i < 4; i++) _RiskRow(i, cities[i]),
        ])),
      ),
      const SizedBox(height: 16),
      SplitRow(
        left: Panel(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          PanelHead('Pressão por território', subtitle: 'Índice composto demonstrativo', trailing: LinkButton('Explorar mapa', () => s.go(PageId.map))),
          HealthMap(selected: s.selectedCity, onSelect: (n) => s.openCity(n, PageId.map)),
          const SizedBox(height: 10),
          const _MapScale(),
        ])),
        right: Panel(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          PanelHead('Alertas para decisão', subtitle: 'Ordenados por impacto potencial',
              trailing: Container(
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                decoration: BoxDecoration(color: const Color(0xFFFFF1E6), borderRadius: BorderRadius.circular(20)),
                child: const Text('07 prioritários', style: TextStyle(color: C.orange, fontWeight: FontWeight.w700, fontSize: 12)),
              )),
          for (final a in const [
            ('Lages', 'Demanda respiratória pode superar a capacidade em 12 dias.', 'Crítico', 'Há 8 min'),
            ('Chapecó', 'Crescimento contínuo de internações por três semanas.', 'Alto', 'Há 34 min'),
            ('Joinville', 'Pressão sobre leitos clínicos acima do limite definido.', 'Alto', 'Há 1h'),
          ])
            InkWell(
              onTap: () => s.openCity(a.$1),
              borderRadius: BorderRadius.circular(10),
              child: Padding(
                padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 4),
                child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Container(width: 4, height: 40, decoration: BoxDecoration(color: riskColor(a.$3), borderRadius: BorderRadius.circular(4))),
                  const SizedBox(width: 12),
                  Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text('${a.$1} · ${a.$3}', style: const TextStyle(fontWeight: FontWeight.w700)),
                    const SizedBox(height: 2),
                    Text(a.$2, style: const TextStyle(color: C.muted, fontSize: 13)),
                  ])),
                  Text(a.$4, style: const TextStyle(color: C.muted, fontSize: 12)),
                  const Icon(Icons.chevron_right, color: C.muted),
                ]),
              ),
            ),
        ])),
      ),
    ]);
  }

  static Widget _leg(Color c, String t) => Row(mainAxisSize: MainAxisSize.min, children: [
        Container(width: 18, height: 3, color: c), const SizedBox(width: 6), Text(t, style: const TextStyle(fontSize: 12, color: C.muted)),
      ]);
}

class _Metric extends StatelessWidget {
  final String label, value, unit, delta, foot;
  final IconData icon;
  final Color deltaColor;
  final bool orange;
  const _Metric(this.label, this.icon, this.value, this.unit, this.delta, this.foot, this.deltaColor, this.orange);
  @override
  Widget build(BuildContext context) => Panel(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            Expanded(child: Text(label, style: const TextStyle(color: C.muted))),
            Container(
              padding: const EdgeInsets.all(7),
              decoration: BoxDecoration(color: (orange ? C.orange : C.green).withValues(alpha: .1), borderRadius: BorderRadius.circular(8)),
              child: Icon(icon, size: 18, color: orange ? C.orange : C.green),
            ),
          ]),
          const SizedBox(height: 10),
          Text.rich(TextSpan(children: [
            TextSpan(text: value, style: const TextStyle(fontSize: 32, fontWeight: FontWeight.w800)),
            TextSpan(text: unit, style: const TextStyle(fontSize: 14, color: C.muted)),
          ])),
          const SizedBox(height: 4),
          Text.rich(TextSpan(style: const TextStyle(fontSize: 12, color: C.muted), children: [
            TextSpan(text: delta, style: TextStyle(color: deltaColor, fontWeight: FontWeight.w700)),
            TextSpan(text: ' $foot'),
          ])),
          const SizedBox(height: 8),
          Sparkline(orange: orange),
        ]),
      );
}

class _RiskRow extends StatelessWidget {
  final int i;
  final City c;
  const _RiskRow(this.i, this.c);
  @override
  Widget build(BuildContext context) => InkWell(
        onTap: () => AppScope.of(context).openCity(c.name),
        borderRadius: BorderRadius.circular(10),
        child: Padding(
          padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 4),
          child: Row(children: [
            Text((i + 1).toString().padLeft(2, '0'), style: const TextStyle(color: C.muted, fontWeight: FontWeight.w700)),
            const SizedBox(width: 14),
            Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(c.name, style: const TextStyle(fontWeight: FontWeight.w700)),
              Text(c.region, style: const TextStyle(color: C.muted, fontSize: 12)),
            ])),
            RiskPill(c.risk),
            const SizedBox(width: 14),
            Text.rich(TextSpan(children: [
              TextSpan(text: '${c.pressure}', style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 18)),
              const TextSpan(text: '/100', style: TextStyle(color: C.muted, fontSize: 11)),
            ])),
            const Icon(Icons.chevron_right, color: C.muted),
          ]),
        ),
      );
}

class _MapScale extends StatelessWidget {
  const _MapScale();
  @override
  Widget build(BuildContext context) => Row(children: [
        const Text('Estável', style: TextStyle(fontSize: 12, color: C.muted)),
        const SizedBox(width: 8),
        for (final c in const [C.sage, C.sand, C.amber, C.orange])
          Expanded(child: Container(height: 8, margin: const EdgeInsets.symmetric(horizontal: 2), decoration: BoxDecoration(color: c, borderRadius: BorderRadius.circular(4)))),
        const SizedBox(width: 8),
        const Text('Crítico', style: TextStyle(fontSize: 12, color: C.muted)),
      ]);
}
