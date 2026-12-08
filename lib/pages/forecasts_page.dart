import 'dart:math' as math;
import 'package:flutter/material.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/charts.dart';
import '../widgets/common.dart';

class ForecastsPage extends StatefulWidget {
  const ForecastsPage({super.key});
  @override
  State<ForecastsPage> createState() => _ForecastsPageState();
}

class _ForecastsPageState extends State<ForecastsPage> {
  String indicator = 'Internações estimadas';

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final city = s.city;
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      PageHeading(
        eyebrow: 'INTELIGÊNCIA PREDITIVA',
        title: 'Previsões assistenciais',
        subtitle: 'Antecipe mudanças de demanda e avalie limites operacionais.',
        trailing: Container(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
          decoration: BoxDecoration(color: C.green.withValues(alpha: .08), borderRadius: BorderRadius.circular(20)),
          child: const Row(mainAxisSize: MainAxisSize.min, children: [
            Icon(Icons.check, size: 16, color: C.green), SizedBox(width: 6),
            Text('Modelo calibrado · 87% confiança', style: TextStyle(color: C.green, fontWeight: FontWeight.w600, fontSize: 13)),
          ]),
        ),
      ),
      FilterBar(children: [
        Dropdown(label: 'Município', value: s.selectedCity, options: [for (final c in cities) c.name], onChanged: s.setCity),
        Dropdown(label: 'Condição', value: s.disease, options: diseases, onChanged: s.setDisease),
        Dropdown(label: 'Indicador', value: indicator, options: const ['Internações estimadas', 'Ocupação de leitos'], onChanged: (v) => setState(() => indicator = v)),
        Dropdown(label: 'Horizonte', value: s.horizon, options: horizons, onChanged: s.setHorizon),
      ]),
      ResponsiveGrid(minItemWidth: 220, children: [
        StatTile(label: 'DEMANDA ATUAL', value: '${city.demand}', foot: 'atendimentos/semana'),
        StatTile(label: 'PICO PROJETADO', value: '${city.demand + 58}', foot: 'na semana 7', valueColor: C.orange),
        StatTile(label: 'CAPACIDADE ESTIMADA', value: '${city.capacity}', foot: 'atendimentos/semana'),
        StatTile(label: 'EXCEDENTE POTENCIAL', value: '+${math.max(12, city.demand + 58 - city.capacity)}', foot: 'requer planejamento', valueColor: C.orange),
      ]),
      const SizedBox(height: 16),
      Panel(child: Column(children: [
        PanelHead('${s.disease} em ${s.selectedCity}', subtitle: 'Histórico observado e projeção probabilística • dados fictícios', trailing: const GhostButton('Exportar')),
        ForecastChart(horizon: s.horizon),
      ])),
      const SizedBox(height: 16),
      SplitRow(
        left: const _Insight(
          warning: true, icon: Icons.warning_amber_rounded, eyebrow: 'SINAL ANTECIPADO', title: 'Capacidade pode ser superada',
          text: 'O cenário central indica excedente a partir da semana 5, com maior pressão entre as semanas 7 e 9.',
        ),
        right: _Insight(
          icon: Icons.route_outlined, eyebrow: 'OPORTUNIDADE OPERACIONAL', title: 'Antecipar coordenação regional',
          text: 'Florianópolis e Criciúma apresentam margem simulada compatível com parte da demanda projetada.',
          action: LinkButton('Simular redistribuição →', () => s.go(PageId.planning)),
        ),
      ),
    ]);
  }
}

class _Insight extends StatelessWidget {
  final bool warning;
  final IconData icon;
  final String eyebrow, title, text;
  final Widget? action;
  const _Insight({this.warning = false, required this.icon, required this.eyebrow, required this.title, required this.text, this.action});
  @override
  Widget build(BuildContext context) => Panel(
        color: warning ? const Color(0xFFFFF4EC) : Colors.white,
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Icon(icon, color: warning ? C.orange : C.green),
          const SizedBox(width: 14),
          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Eyebrow(eyebrow, color: warning ? C.orange : C.green2),
            const SizedBox(height: 6),
            Text(title, style: Theme.of(context).textTheme.titleMedium),
            const SizedBox(height: 6),
            Text(text, style: const TextStyle(color: C.muted, height: 1.45)),
            if (action != null) Padding(padding: const EdgeInsets.only(top: 6), child: action!),
          ])),
        ]),
      );
}
