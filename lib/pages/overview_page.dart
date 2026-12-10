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
    final overview = s.overview;
    if (overview == null) {
      return const EmptyPanel(
        title: 'Visão geral regional indisponível',
        message: 'Confira se os dados foram carregados para o recorte selecionado.',
      );
    }

    final kpis = overview.kpis;
    final occColor = occupancyStatusColor(kpis.hasOccupancyData ? kpis.occupancyRate : null);
    final series = overview.capacitySeries;
    final hasDelta = series.length >= 2 &&
        series.last.hasOccupancyData && series[series.length - 2].hasOccupancyData;
    final evaluated = overview.municipalities.where((m) => m.currentIndicator.hasOccupancyData).length;

    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      PageHeading(
        eyebrow: 'CENTRO DE INTELIGÊNCIA REGIONAL · SC',
        title: 'Visão geral da rede',
        subtitle:
            '${overview.region.name} (${overview.region.regionId}) · ${BedTypes.label(overview.bedType)} · Competência\u00A0${fmtMonthLabel(overview.referenceMonth).replaceAll('/', '\u2060/')}',
        trailing: Wrap(spacing: 8, runSpacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: [
          SourceBadge(overview.source),
          if (overview.simulated) const SimulatedBadge(),
          Row(mainAxisSize: MainAxisSize.min, children: [
            const Icon(Icons.schedule, size: 14, color: C.muted),
            const SizedBox(width: 4),
            Text(fmtDateTimePtBr(overview.updatedAt), style: const TextStyle(color: C.muted, fontSize: 12)),
          ]),
        ]),
      ),

      // RN-06: Alertas críticos no topo do painel
      if (overview.alerts.isNotEmpty)
        Panel(
          color: C.statusCritical.withValues(alpha: .06),
          borderColor: C.statusCritical.withValues(alpha: .45),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            LayoutBuilder(builder: (context, c) {
              final count = overview.alerts.length;
              final countLabel = count == 1 ? '1 crítico' : '$count críticos';
              final unitLabel = count == 1 ? '1 município' : '$count municípios';
              final badge = Container(
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                decoration: BoxDecoration(color: C.statusCritical, borderRadius: BorderRadius.circular(20)),
                child: Text(
                  countLabel,
                  style: const TextStyle(color: Colors.white, fontSize: 12, fontWeight: FontWeight.w700),
                ),
              );
              final titleBlock = Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                const Text(
                  'Alertas críticos de sobrecarga (> 85%)',
                  style: TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: C.statusCritical),
                ),
                Text(
                  '$unitLabel com ocupação estimada ou prevista em faixa crítica (RN-06).',
                  style: const TextStyle(color: C.muted, fontSize: 12),
                ),
              ]);
              if (c.maxWidth < 460) {
                return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    const Padding(
                      padding: EdgeInsets.only(top: 2),
                      child: Icon(Icons.warning_amber_rounded, color: C.statusCritical, size: 22),
                    ),
                    const SizedBox(width: 10),
                    Expanded(child: titleBlock),
                  ]),
                  const SizedBox(height: 8),
                  badge,
                ]);
              }
              return Row(children: [
                const Icon(Icons.warning_amber_rounded, color: C.statusCritical, size: 22),
                const SizedBox(width: 10),
                Expanded(child: titleBlock),
                const SizedBox(width: 10),
                badge,
              ]);
            }),
            const SizedBox(height: 14),
            for (final alert in overview.alerts) _CriticalAlertCard(alert: alert),
          ]),
        )
      else if (kpis.hasOccupancyData)
        const Note(
          strong: 'Nenhum alerta crítico no recorte',
          text: 'As taxas de ocupação estimada e prevista ficam em até 85% nos municípios avaliados.',
        ),

      if (!kpis.hasOccupancyData)
        const Note(
          strong: 'Ocupação regional indisponível',
          text: 'A taxa regional depende de registros de internação em todos os municípios com leitos SUS do tipo escolhido.',
          warning: true,
        ),

      const SizedBox(height: 16),

      ResponsiveGrid(minItemWidth: 250, children: [
        _Metric(
          'Ocupação estimada',
          Icons.bed_outlined,
          kpis.hasOccupancyData ? fmtDecimal(kpis.occupancyRate) : OccupancyStatuses.noData,
          kpis.hasOccupancyData ? '%' : '',
          hasDelta ? fmtDeltaPp(kpis.occupancyDeltaPp) : '',
          hasDelta ? 'vs. mês anterior' : 'Diárias do SIH/SUS e leitos do CNES',
          occColor,
          occColor,
        ),
        _Metric(
          'Leitos disponíveis',
          Icons.local_hospital_outlined,
          kpis.hasOccupancyData ? '${kpis.availableBeds}' : OccupancyStatuses.noData,
          kpis.hasOccupancyData ? ' de ${kpis.totalBeds}' : '',
          kpis.hasOccupancyData ? '${kpis.occupiedBeds} ocupados (estimativa)' : '${kpis.totalBeds} leitos SUS cadastrados',
          '',
          kpis.hasOccupancyData ? C.green2 : C.muted,
          kpis.hasOccupancyData ? C.green2 : C.muted,
        ),
        _Metric(
          'Municípios em risco',
          Icons.warning_amber_rounded,
          '${kpis.municipalitiesAtRisk}',
          ' de $evaluated',
          'Atenção / Crítico',
          'entre os municípios avaliados',
          kpis.municipalitiesAtRisk > 0 ? C.statusCritical : C.muted,
          kpis.municipalitiesAtRisk > 0 ? C.statusCritical : C.muted,
        ),
        _Metric(
          'Alertas ativos',
          Icons.notifications_active_outlined,
          '${kpis.activeAlerts}',
          ' alerta(s)',
          '${fmtInt(kpis.monthlyAdmissions)} internações',
          'registradas no SIH/SUS',
          kpis.criticalAlerts > 0 ? C.statusCritical : C.muted,
          kpis.criticalAlerts > 0 ? C.statusCritical : C.muted,
        ),
      ]),

      const SizedBox(height: 16),

      SplitRow(
        leftFlex: 3,
        rightFlex: 2,
        left: Panel(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            PanelHead(
              'Evolução da ocupação estimada',
              subtitle: '${overview.region.name} · ${BedTypes.label(overview.bedType)}',
              trailing: SourceBadge(overview.source),
            ),
            CapacityChart(series: overview.capacitySeries),
            const SizedBox(height: 12),
            Wrap(spacing: 16, runSpacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: [
              _leg(C.orange, 'Taxa estimada'),
              _leg(C.statusCritical, 'Limite crítico (85%)'),
              _leg(C.statusAttention, 'Faixa atenção (75%)'),
              if (s.hasModule(AppModules.forecasts))
                LinkButton('Analisar demanda projetada →', () => s.go(PageId.forecasts)),
            ]),
          ]),
        ),
        right: Panel(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            PanelHead(
              'Municípios monitorados',
              subtitle: 'Ordenados pela ocupação estimada na competência',
              trailing: s.hasModule(AppModules.map) ? LinkButton('Ver mapa', () => s.go(PageId.map)) : null,
            ),
            if (overview.municipalities.isEmpty)
              const Padding(
                padding: EdgeInsets.symmetric(vertical: 16),
                child: Text('Nenhum município com leitos deste tipo na região selecionada.', style: TextStyle(color: C.muted)),
              )
            else
              for (var i = 0; i < overview.municipalities.length; i++)
                _MunicipalityRow(index: i, municipality: overview.municipalities[i]),
          ]),
        ),
      ),

      const SizedBox(height: 16),

      SplitRow(
        left: Panel(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            PanelHead(
              'Pressão por território (SC)',
              subtitle: 'Clique em um polo autorizado para alternar a Região de Saúde',
              trailing: s.hasModule(AppModules.map) ? LinkButton('Explorar mapa', () => s.go(PageId.map)) : null,
            ),
            HealthMap(
              territories: overview.territoryMap,
              selectedHub: s.activeTerritoryHub,
              onSelectHub: (hub) => s.selectTerritoryHub(hub),
              showLabels: true,
            ),
            const SizedBox(height: 10),
            const _MapScale(),
          ]),
        ),
        right: Panel(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            PanelHead(
              'Panorama macrorregional',
              subtitle: 'Ocupação estimada por polo de Santa Catarina',
              trailing: const SourceBadge('CNES + SIH/SUS'),
            ),
            if (overview.territoryMap.isEmpty)
              const Text('Sem dados territoriais disponíveis.', style: TextStyle(color: C.muted))
            else
              for (final t in overview.territoryMap)
                Builder(builder: (context) {
                  final canOpenRegion = s.hasModule(AppModules.overview, t.primaryRegionId);
                  return InkWell(
                    onTap: canOpenRegion ? () => s.selectRegion(t.primaryRegionId) : null,
                    borderRadius: BorderRadius.circular(10),
                    child: Padding(
                      padding: const EdgeInsets.symmetric(vertical: 10, horizontal: 4),
                      child: Row(children: [
                        Container(
                          width: 10,
                          height: 10,
                          decoration: BoxDecoration(color: occupancyStatusColor(t.estimatedRate), shape: BoxShape.circle),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                            Text(t.hub, style: const TextStyle(fontWeight: FontWeight.w700)),
                            Text(
                              t.macroRegion,
                              style: const TextStyle(color: C.muted, fontSize: 12),
                            ),
                            Text(
                              t.hasOccupancyData
                                  ? '${t.occupiedBeds}/${t.totalBeds}\u00A0leitos'
                                  : '${t.totalBeds} leitos SUS cadastrados',
                              style: const TextStyle(color: C.muted, fontSize: 11),
                            ),
                          ]),
                        ),
                        if (t.hasOccupancyData) ...[RiskPill(t.status), const SizedBox(width: 10)],
                        Text(
                          fmtOccupancy(t.estimatedRate),
                          style: TextStyle(fontWeight: FontWeight.w800, color: occupancyStatusColor(t.estimatedRate)),
                        ),
                        if (canOpenRegion) const Icon(Icons.chevron_right, color: C.muted, size: 18),
                      ]),
                    ),
                  );
                }),
          ]),
        ),
      ),
    ]);
  }

  static Widget _leg(Color c, String t) => Row(mainAxisSize: MainAxisSize.min, children: [
        Container(width: 16, height: 3, color: c),
        const SizedBox(width: 6),
        Text(t, style: const TextStyle(fontSize: 12, color: C.muted)),
      ]);
}

class _CriticalAlertCard extends StatelessWidget {
  final OverloadAlert alert;
  const _CriticalAlertCard({required this.alert});

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final curr = alert.currentIndicator;
    final fore = alert.forecast7dIndicator;
    return Container(
      margin: const EdgeInsets.only(bottom: 10),
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: C.statusCritical.withValues(alpha: .35)),
      ),
      child: Wrap(
        spacing: 16,
        runSpacing: 12,
        alignment: WrapAlignment.spaceBetween,
        crossAxisAlignment: WrapCrossAlignment.center,
        children: [
          ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 680),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
                RiskPill(curr.status),
                Text(alert.municipalityName, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16)),
              ]),
              if (alert.hospitalName != null) ...[
                const SizedBox(height: 3),
                Text(
                  '${alert.hospitalName} (CNES ${alert.hospitalCnes ?? '-'})',
                  style: const TextStyle(color: C.muted, fontSize: 12),
                ),
              ],
              const SizedBox(height: 6),
              Text(alert.reason, style: const TextStyle(height: 1.35)),
              const SizedBox(height: 8),
              Wrap(spacing: 8, runSpacing: 6, children: [
                _chip(
                  'Estimativa ${fmtOccupancy(curr.estimatedRate)} · ${curr.bedSummary}',
                  occupancyStatusColor(curr.estimatedRate),
                ),
                _chip('Previsão 7d · ${fmtOccupancy(fore.estimatedRate)} · ${alert.forecastAdmissions7d} int./7d',
                    occupancyStatusColor(fore.estimatedRate)),
                SourceBadge(alert.source),
                if (alert.simulated) const SimulatedBadge(),
              ]),
            ]),
          ),
          if (s.hasModule(AppModules.cities) || s.hasModule(AppModules.planning))
            Wrap(spacing: 8, runSpacing: 8, children: [
              if (s.hasModule(AppModules.cities))
                OutlinedButton(
                  onPressed: () => s.openMunicipality(alert.municipalityId),
                  style: OutlinedButton.styleFrom(foregroundColor: C.green, side: const BorderSide(color: C.line)),
                  child: const Text('Diagnóstico'),
                ),
              if (s.hasModule(AppModules.planning))
                FilledButton.icon(
                  key: Key('alert_simulate_button_${alert.municipalityId}'),
                  onPressed: () => s.openSimulationForMunicipality(alert.municipalityId),
                  icon: const Icon(Icons.route_outlined, size: 17),
                  label: const Text('Simular remanejamento'),
                  style: FilledButton.styleFrom(backgroundColor: C.statusCritical),
                ),
            ]),
        ],
      ),
    );
  }

  Widget _chip(String text, Color color) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
        decoration: BoxDecoration(color: color.withValues(alpha: .10), borderRadius: BorderRadius.circular(16)),
        child: Text(text, style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: color)),
      );
}

class _Metric extends StatelessWidget {
  final String label, value, unit, delta, foot;
  final IconData icon;
  final Color deltaColor, accentColor;
  const _Metric(this.label, this.icon, this.value, this.unit, this.delta, this.foot, this.deltaColor, this.accentColor);
  @override
  Widget build(BuildContext context) => Panel(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            Expanded(child: Text(label, style: const TextStyle(color: C.muted))),
            Container(
              padding: const EdgeInsets.all(7),
              decoration: BoxDecoration(color: accentColor.withValues(alpha: .12), borderRadius: BorderRadius.circular(8)),
              child: Icon(icon, size: 18, color: accentColor),
            ),
          ]),
          const SizedBox(height: 10),
          Text.rich(TextSpan(children: [
            TextSpan(text: value, style: TextStyle(fontSize: 30, fontWeight: FontWeight.w800, color: accentColor)),
            TextSpan(text: unit, style: const TextStyle(fontSize: 14, color: C.muted)),
          ])),
          const SizedBox(height: 4),
          Text.rich(TextSpan(style: const TextStyle(fontSize: 12, color: C.muted), children: [
            TextSpan(text: delta, style: TextStyle(color: deltaColor, fontWeight: FontWeight.w700)),
            TextSpan(text: ' $foot'),
          ])),
        ]),
      );
}

class _MunicipalityRow extends StatelessWidget {
  final int index;
  final MunicipalitySummary municipality;
  const _MunicipalityRow({required this.index, required this.municipality});
  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final canOpenCities = s.hasModule(AppModules.cities);
    final ind = municipality.currentIndicator;
    final color = occupancyStatusColor(ind.estimatedRate);
    return InkWell(
      onTap: canOpenCities ? () => s.openMunicipality(municipality.municipalityId) : null,
      borderRadius: BorderRadius.circular(10),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 11, horizontal: 4),
        child: Row(children: [
          Text((index + 1).toString().padLeft(2, '0'), style: const TextStyle(color: C.muted, fontWeight: FontWeight.w700)),
          const SizedBox(width: 12),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(municipality.name, style: const TextStyle(fontWeight: FontWeight.w700)),
              Text(
                'IBGE ${municipality.ibgeCode} · ${ind.bedSummary}',
                style: const TextStyle(color: C.muted, fontSize: 12),
              ),
            ]),
          ),
          if (ind.hasOccupancyData) ...[RiskPill(ind.status), const SizedBox(width: 10)],
          Text(fmtOccupancy(ind.estimatedRate), style: TextStyle(fontWeight: FontWeight.w800, fontSize: 15, color: color)),
          if (canOpenCities) const Icon(Icons.chevron_right, color: C.muted, size: 18),
        ]),
      ),
    );
  }
}

class _MapScale extends StatelessWidget {
  const _MapScale();
  @override
  Widget build(BuildContext context) => const Wrap(spacing: 12, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
        _ScaleDot(C.statusNormal, 'Normal (< 75%)'),
        _ScaleDot(C.statusAttention, 'Atenção (75%–85%)'),
        _ScaleDot(C.statusCritical, 'Crítico (> 85%)'),
        _ScaleDot(C.muted, OccupancyStatuses.noData),
      ]);
}

class _ScaleDot extends StatelessWidget {
  final Color color;
  final String label;
  const _ScaleDot(this.color, this.label);
  @override
  Widget build(BuildContext context) => Row(mainAxisSize: MainAxisSize.min, children: [
        Container(width: 12, height: 8, decoration: BoxDecoration(color: color, borderRadius: BorderRadius.circular(4))),
        const SizedBox(width: 6),
        Text(label, style: const TextStyle(fontSize: 12, color: C.muted)),
      ]);
}
