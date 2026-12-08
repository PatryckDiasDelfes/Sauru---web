import 'package:flutter/material.dart';

import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/common.dart';
import '../widgets/forecast_series_chart.dart';

class ForecastsPage extends StatelessWidget {
  const ForecastsPage({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final city = state.city;
    final forecast = state.forecast;
    final firstPressure = forecast.firstPressureWeek;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        PageHeading(
          eyebrow: 'INTELIGÊNCIA PREDITIVA',
          title: 'Previsões assistenciais',
          subtitle: 'Explore cenários de demanda e compare com a capacidade informada.',
          trailing: Container(
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
            decoration: BoxDecoration(
              color: C.amber.withValues(alpha: .12),
              borderRadius: BorderRadius.circular(20),
            ),
            child: const Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                Icon(Icons.science_outlined, size: 16, color: C.amber),
                SizedBox(width: 6),
                Text(
                  'Projeção heurística demonstrativa',
                  style: TextStyle(color: C.green, fontWeight: FontWeight.w600, fontSize: 12),
                ),
              ],
            ),
          ),
        ),
        const Note(
          warning: true,
          strong: 'Não é previsão de IA validada.',
          text: 'O cálculo aplica a tendência mensal fictícia do município e uma faixa de sensibilidade ilustrativa. Não utilizar para decisões assistenciais.',
        ),
        FilterBar(children: [
          Dropdown(
            label: 'Município',
            value: state.selectedCity,
            options: [for (final cityOption in cities) cityOption.name],
            onChanged: state.setCity,
          ),
          Dropdown(
            label: 'Horizonte',
            value: state.horizon,
            options: horizons,
            onChanged: state.setHorizon,
          ),
        ]),
        ResponsiveGrid(minItemWidth: 220, children: [
          StatTile(
            label: 'DEMANDA ATUAL',
            value: fmtInt(forecast.currentDemand),
            foot: 'atendimentos/semana · fixture',
          ),
          StatTile(
            label: 'PICO DO CENÁRIO',
            value: fmtInt(forecast.peakDemand.ceil()),
            foot: forecast.peakWeek == 0 ? 'sem crescimento projetado' : 'na semana ${forecast.peakWeek}',
            valueColor: C.orange,
          ),
          StatTile(
            label: 'CAPACIDADE INFORMADA',
            value: fmtInt(forecast.capacity),
            foot: 'atendimentos/semana · fixture',
          ),
          StatTile(
            label: 'EXCEDENTE POTENCIAL',
            value: forecast.exceedsCapacity ? '+${fmtInt(forecast.potentialExcess.ceil())}' : '0',
            foot: forecast.exceedsCapacity ? 'no pico do cenário' : 'não supera a capacidade no cenário',
            valueColor: forecast.exceedsCapacity ? C.orange : C.green,
          ),
        ]),
        const SizedBox(height: 16),
        Panel(
          child: Column(
            children: [
              PanelHead(
                'Demanda assistencial em ${city.name}',
                subtitle: 'Projeção calculada no dispositivo • conjunto demonstrativo',
              ),
              ForecastSeriesChart(result: forecast),
              const SizedBox(height: 12),
              Align(
                alignment: Alignment.centerLeft,
                child: Text(
                  forecast.methodology,
                  style: const TextStyle(color: C.muted, fontSize: 12, height: 1.4),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: 16),
        SplitRow(
          left: _Insight(
            warning: forecast.exceedsCapacity,
            icon: forecast.exceedsCapacity ? Icons.warning_amber_rounded : Icons.check_circle_outline,
            eyebrow: 'LEITURA DO CENÁRIO',
            title: forecast.exceedsCapacity ? 'Capacidade pode ser superada' : 'Sem excedente neste cenário',
            text: firstPressure == null
                ? 'A projeção heurística não ultrapassa a capacidade informada no horizonte selecionado.'
                : 'A projeção heurística ultrapassa a capacidade informada a partir da semana $firstPressure. O resultado depende das premissas fictícias do conjunto.',
          ),
          right: _Insight(
            icon: Icons.route_outlined,
            eyebrow: 'PRÓXIMA ANÁLISE',
            title: 'Avaliar alternativas regionais',
            text: 'Consulte o módulo de planejamento para comparar cenários matemáticos. Disponibilidade e compatibilidade precisam ser verificadas pelos responsáveis.',
            action: LinkButton('Abrir planejamento →', () => state.go(PageId.planning)),
          ),
        ),
      ],
    );
  }
}

class _Insight extends StatelessWidget {
  const _Insight({
    required this.icon,
    required this.eyebrow,
    required this.title,
    required this.text,
    this.warning = false,
    this.action,
  });

  final bool warning;
  final IconData icon;
  final String eyebrow;
  final String title;
  final String text;
  final Widget? action;

  @override
  Widget build(BuildContext context) => Panel(
        color: warning ? const Color(0xFFFFF4EC) : Colors.white,
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(icon, color: warning ? C.orange : C.green),
            const SizedBox(width: 14),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Eyebrow(eyebrow, color: warning ? C.orange : C.green2),
                  const SizedBox(height: 6),
                  Text(title, style: Theme.of(context).textTheme.titleMedium),
                  const SizedBox(height: 6),
                  Text(text, style: const TextStyle(color: C.muted, height: 1.45)),
                  if (action != null) Padding(
                    padding: const EdgeInsets.only(top: 6),
                    child: action!,
                  ),
                ],
              ),
            ),
          ],
        ),
      );
}
