import 'package:flutter/material.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/charts.dart';
import '../widgets/common.dart';

class ForecastsPage extends StatelessWidget {
  const ForecastsPage({super.key});

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final forecast = s.forecast;
    final municipalities = s.municipalities;

    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      PageHeading(
        eyebrow: 'INTELIGÊNCIA PREDITIVA (RN-05 · RN-06)',
        title: 'Previsões assistenciais',
        subtitle: 'Projeção de internações e ocupação para os próximos 7 dias com base no histórico do SIH/SUS.',
        trailing: Wrap(spacing: 8, runSpacing: 8, children: [
          SourceBadge(forecast?.source ?? 'SIH/SUS + CNES'),
          const SimulatedBadge(label: 'Projeção 7d · Simulado'),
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
          Container(
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
            decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(10), border: Border.all(color: C.line)),
            child: Row(mainAxisSize: MainAxisSize.min, children: [
              const Icon(Icons.schedule, size: 16, color: C.green2),
              const SizedBox(width: 6),
              Flexible(
                child: Text(
                  'Calculado em ${fmtDateTimePtBr(forecast.calculatedAt)}',
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w600, color: C.green),
                ),
              ),
            ]),
          ),
      ]),
      if (forecast == null)
        const EmptyPanel(
          title: 'Carregando previsão de 7 dias',
          message: 'Calculando média histórica do mesmo período ajustada pela tendência recente.',
        )
      else ...[
        ResponsiveGrid(minItemWidth: 220, children: [
          StatTile(
            label: 'INTERNAÇÕES PREVISTAS (7D)',
            value: fmtInt(forecast.forecastAdmissions7d),
            foot: 'média histórica × tendência ${fmtSignedPercent(forecast.trendPercent)}',
            valueColor: forecast.exceedsCriticalLimit ? C.statusCritical : C.green,
            badge: const SimulatedBadge(),
          ),
          StatTile(
            label: 'OCUPAÇÃO ATUAL',
            value: fmtPercent(forecast.currentIndicator.occupancyRate),
            foot:
                '${forecast.currentIndicator.occupiedBeds}/${forecast.currentIndicator.totalBeds} leitos (${forecast.currentIndicator.availableBeds == 1 ? '1 livre' : '${forecast.currentIndicator.availableBeds} livres'})',
            valueColor: occupancyStatusColor(forecast.currentIndicator.occupancyRate),
            badge: RiskPill(forecast.currentIndicator.status),
          ),
          StatTile(
            label: 'OCUPAÇÃO PREVISTA (7D)',
            value: fmtPercent(forecast.forecast7dIndicator.occupancyRate),
            foot: '${forecast.forecast7dIndicator.occupiedBeds}/${forecast.forecast7dIndicator.totalBeds} leitos projetados',
            valueColor: occupancyStatusColor(forecast.forecast7dIndicator.occupancyRate),
            badge: RiskPill(forecast.forecast7dIndicator.status),
          ),
          StatTile(
            label: 'INTERNAÇÕES NO MÊS',
            value: fmtInt(forecast.currentMonthAdmissions),
            foot: 'Competência ${fmtMonthLabel(forecast.referenceMonth)} · SIH/SUS',
          ),
        ]),
        const SizedBox(height: 16),
        Panel(
          child: Column(children: [
            PanelHead(
              'Curva de tendência · ${forecast.municipalityName}',
              subtitle:
                  '${BedTypes.label(forecast.bedType)} · CIR ${forecast.healthRegionName}'
                  '${forecast.hospitalName != null ? ' · ${forecast.hospitalName} (CNES ${forecast.hospitalCnes ?? '-'})' : ''}',
              trailing: SourceBadge(forecast.source),
            ),
            ForecastChart(
              observed: forecast.observedSeries,
              projected: forecast.projectedSeries,
            ),
          ]),
        ),
        const SizedBox(height: 16),
        SplitRow(
          left: _Insight(
            critical: forecast.exceedsCriticalLimit,
            icon: forecast.exceedsCriticalLimit ? Icons.warning_amber_rounded : Icons.check_circle_outline,
            eyebrow: forecast.exceedsCriticalLimit ? 'SINAL CRÍTICO (> 85%)' : 'MONITORAMENTO PREVENTIVO',
            title: forecast.exceedsCriticalLimit ? 'Risco de sobrecarga nos próximos 7 dias' : 'Capacidade dentro da faixa segura',
            text: forecast.earlyWarningMessage,
          ),
          right: _Insight(
            icon: Icons.route_outlined,
            eyebrow: 'OPORTUNIDADE OPERACIONAL (RN-07)',
            title: 'Coordenação regional preventiva',
            text: forecast.operationalOpportunityMessage,
            action: s.hasModule(AppModules.planning)
                ? LinkButton(
                    'Simular redistribuição →',
                    () => s.openSimulationForMunicipality(forecast.municipalityId),
                  )
                : null,
          ),
        ),
      ],
    ]);
  }
}

class _Insight extends StatelessWidget {
  final bool critical;
  final IconData icon;
  final String eyebrow, title, text;
  final Widget? action;
  const _Insight({
    this.critical = false,
    required this.icon,
    required this.eyebrow,
    required this.title,
    required this.text,
    this.action,
  });

  @override
  Widget build(BuildContext context) {
    final accent = critical ? C.statusCritical : C.green;
    return Panel(
      color: critical ? C.statusCritical.withValues(alpha: .06) : Colors.white,
      borderColor: critical ? C.statusCritical.withValues(alpha: .35) : C.line,
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Icon(icon, color: accent),
        const SizedBox(width: 14),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Eyebrow(eyebrow, color: accent),
            const SizedBox(height: 6),
            Text(title, style: Theme.of(context).textTheme.titleMedium),
            const SizedBox(height: 6),
            Text(text, style: const TextStyle(color: C.muted, height: 1.45)),
            if (action != null) Padding(padding: const EdgeInsets.only(top: 6), child: action!),
          ]),
        ),
      ]),
    );
  }
}
