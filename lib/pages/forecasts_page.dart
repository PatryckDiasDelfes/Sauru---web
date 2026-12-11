import 'dart:math' as math;

import 'package:flutter/material.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/common.dart';

class ForecastsPage extends StatelessWidget {
  const ForecastsPage({super.key});

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final forecast = s.forecast;
    final projection = forecast?.bedDayForecast;
    final municipalities = s.municipalities;

    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      PageHeading(
        eyebrow: 'PREVISÃO MENSAL',
        title: 'Previsões assistenciais',
        subtitle: 'Demanda projetada e capacidade de leitos SUS na próxima competência.',
        trailing: Wrap(spacing: 8, runSpacing: 8, children: [
          SourceBadge(forecast?.source ?? 'SIH/SUS + CNES'),
          const SimulatedBadge(label: 'Projeção mensal'),
        ]),
      ),
      FilterBar(children: [
        if (municipalities.isNotEmpty)
          SelectDropdown(
            label: 'Município',
            value: s.selectedMunicipality?.municipalityId,
            options: [for (final m in municipalities) SelectOption(m.municipalityId, m.name)],
            onChanged: s.setSelectedMunicipality,
          ),
        if (forecast != null)
          Text(
            'Calculado em ${fmtDateTimePtBr(forecast.calculatedAt)}',
            style: const TextStyle(color: C.muted, fontSize: 13),
          ),
      ]),
      if (forecast == null)
        EmptyPanel(
          title: s.loadingSubView ? 'Carregando projeção mensal' : 'Previsão indisponível',
          message: s.loadingSubView
              ? 'Consultando as diárias de internação e a capacidade do município.'
              : 'Confira se os dados do recorte selecionado foram carregados.',
        )
      else ...[
        if (projection == null)
          const EmptyPanel(
            title: 'Sem dados para a projeção mensal',
            message: 'O cálculo exige registros de internação e leitos SUS do tipo selecionado na competência-base.',
          )
        else
          _MonthlyCapacityPanel(forecast: forecast, projection: projection),
        if (projection != null && s.hasModule(AppModules.planning)) ...[
          const SizedBox(height: 16),
          Panel(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              PanelHead(
                'Receptores na janela projetada',
                subtitle: forecast.operationalOpportunityMessage,
              ),
              LinkButton(
                'Simular remanejamento →',
                () => s.openSimulationForMunicipality(forecast.municipalityId),
              ),
            ]),
          ),
        ],
      ],
    ]);
  }
}

class _MonthlyCapacityPanel extends StatelessWidget {
  final MunicipalityForecast forecast;
  final BedDayForecast projection;

  const _MonthlyCapacityPanel({required this.forecast, required this.projection});

  @override
  Widget build(BuildContext context) {
    final pressureColor = occupancyStatusColor(projection.pressurePercent);
    final hasDeficit = projection.deficitBedDays > 0;
    final scale = math.max(projection.demandBedDays, projection.capacityBedDays);
    final windowDays = projection.windowDays;
    final history = switch (projection.seasonalMonths) {
      0 => 'Média dos meses recentes disponíveis',
      1 => 'Histórico do mesmo mês em um ano anterior',
      final count => 'Histórico do mesmo mês em $count anos anteriores',
    };

    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Panel(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          PanelHead(
            '${forecast.municipalityName} · ${BedTypes.label(forecast.bedType)}',
            subtitle: 'Janela ${projection.granularity} de ${fmtDatePtBr(projection.windowStart)} '
                'a ${fmtDatePtBr(projection.windowEnd)}',
          ),
          _BedDaysBar(
            label: 'Demanda projetada',
            bedDays: projection.demandBedDays,
            scale: scale,
            color: pressureColor,
          ),
          const SizedBox(height: 14),
          _BedDaysBar(
            label: 'Capacidade de referência',
            bedDays: projection.capacityBedDays,
            scale: scale,
            color: C.green2,
          ),
          const SizedBox(height: 8),
          Text(
            '${fmtInt(projection.referenceBeds)} leitos SUS de '
            '${fmtMonthLabel(projection.capacityReferenceMonth)} × $windowDays dias da janela',
            style: const TextStyle(color: C.muted, fontSize: 12),
          ),
          const SizedBox(height: 4),
          Text(
            '$history. As diárias do SIH/SUS são estimadas por tipo de leito usando a composição do CNES.',
            style: const TextStyle(color: C.muted, fontSize: 12),
          ),
        ]),
      ),
      const SizedBox(height: 16),
      ResponsiveGrid(minItemWidth: 220, children: [
        StatTile(
          label: 'PRESSÃO PROJETADA',
          value: fmtProjectedPressure(projection.pressurePercent),
          foot: 'Alerta crítico acima de 85% da capacidade',
          valueColor: pressureColor,
          badge: RiskPill(projection.status),
        ),
        StatTile(
          label: hasDeficit ? 'DÉFICIT PROJETADO' : 'MARGEM PROJETADA',
          value: fmtInt(hasDeficit ? projection.deficitBedDays : projection.marginBedDays),
          foot: hasDeficit
              ? 'Leitos-dia acima da capacidade total'
              : 'Leitos-dia até o limite da capacidade total',
          valueColor: hasDeficit ? C.statusCritical : C.text,
        ),
      ]),
    ]);
  }

}

class _BedDaysBar extends StatelessWidget {
  final String label;
  final int bedDays;
  final int scale;
  final Color color;

  const _BedDaysBar({required this.label, required this.bedDays, required this.scale, required this.color});

  @override
  Widget build(BuildContext context) {
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Row(children: [
        Expanded(child: Text(label, style: const TextStyle(fontWeight: FontWeight.w600))),
        const SizedBox(width: 8),
        Text('${fmtInt(bedDays)} leitos-dia', style: TextStyle(color: color, fontWeight: FontWeight.w700)),
      ]),
      const SizedBox(height: 6),
      Bar(bedDays / scale, color: color),
    ]);
  }
}
