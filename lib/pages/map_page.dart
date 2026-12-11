import 'package:flutter/material.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/charts.dart';
import '../widgets/common.dart';

class MapPage extends StatelessWidget {
  const MapPage({super.key});

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final overview = s.overview;
    final mun = s.selectedMunicipality;

    if (overview == null) {
      return const EmptyPanel(
        title: 'Mapa de saúde indisponível',
        message: 'Verifique se os dados do recorte selecionado foram carregados.',
      );
    }

    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      PageHeading(
        eyebrow: 'ANÁLISE TERRITORIAL · SANTA CATARINA',
        title: 'Mapa de saúde',
        subtitle: 'Identifique sobrecargas por macrorregião e municípios receptores viáveis na mesma CIR.',
        trailing: Wrap(spacing: 8, children: [
          SourceBadge(overview.source),
          if (overview.simulated) const SimulatedBadge(),
        ]),
      ),
      FilterBar(children: [
        if (overview.municipalities.isNotEmpty)
          SelectDropdown(
            label: 'Município em foco',
            value: mun?.municipalityId,
            options: [for (final m in overview.municipalities) SelectOption(m.municipalityId, m.name)],
            onChanged: s.setSelectedMunicipality,
          ),
      ]),
      SplitRow(
        leftFlex: 3,
        rightFlex: 2,
        left: Panel(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            const Text('Santa Catarina', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
            Text(
              '6 polos macrorregionais · ${BedTypes.label(overview.bedType)} · clique para alternar a região',
              style: const TextStyle(color: C.muted, fontSize: 12),
            ),
            const SizedBox(height: 16),
            HealthMap(
              large: true,
              territories: overview.territoryMap,
              selectedHub: s.activeTerritoryHub,
              onSelectHub: (hub) => s.selectTerritoryHub(hub),
            ),
            const SizedBox(height: 16),
            const Wrap(spacing: 14, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
              Text('Classificação RN-04:', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 12)),
              _LegendItem(C.statusNormal, 'Normal (< 75%)'),
              _LegendItem(C.statusAttention, 'Atenção (75%–85%)'),
              _LegendItem(C.statusCritical, 'Crítico (> 85%)'),
              _LegendItem(C.muted, OccupancyStatuses.noData),
            ]),
          ]),
        ),
        right: mun == null
            ? const EmptyPanel(
                title: 'Nenhum hospital com este tipo de leito',
                message: 'Selecione outra Região de Saúde ou altere o tipo de leito no topo.',
              )
            : _MunicipalityInspector(municipality: mun, receivers: s.receivers),
      ),
    ]);
  }
}

class _MunicipalityInspector extends StatelessWidget {
  final MunicipalitySummary municipality;
  final List<ReceiverMunicipality> receivers;

  const _MunicipalityInspector({required this.municipality, required this.receivers});

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final ind = municipality.currentIndicator;
    final statusColor = occupancyStatusColor(ind.estimatedRate);
    final forecast = municipality.forecast7dIndicator;

    return Panel(
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Wrap(spacing: 6, runSpacing: 6, children: [
              if (ind.hasOccupancyData) RiskPill(ind.status),
              if (ind.simulated) const SimulatedBadge(),
            ]),
          ),
          const SizedBox(width: 8),
          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
            const Eyebrow('OCUPAÇÃO ESTIMADA', color: C.muted),
            Text(
              fmtOccupancy(ind.estimatedRate),
              style: TextStyle(fontSize: ind.hasOccupancyData ? 30 : 22, fontWeight: FontWeight.w800, color: statusColor),
            ),
          ]),
        ]),
        const SizedBox(height: 4),
        Text(municipality.name, style: Theme.of(context).textTheme.headlineMedium),
        Text(
          'CIR ${municipality.healthRegionName} · IBGE ${municipality.ibgeCode}'
          '${municipality.hospitalCnes != null ? ' · CNES ${municipality.hospitalCnes}' : ''}',
          style: const TextStyle(color: C.muted, fontSize: 12),
        ),
        if (municipality.hospitalName != null) ...[
          const SizedBox(height: 2),
          Text(municipality.hospitalName!, style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600)),
        ],
        const SizedBox(height: 16),
        if (ind.hasOccupancyData) ...[
          _bar('Leitos ocupados (estimativa)', '${ind.occupiedBeds} de ${ind.totalBeds}', ind.occupiedBeds / ind.totalBeds, statusColor),
          _bar(
            'Leitos disponíveis (estimativa)',
            ind.availableBeds == 1 ? '1 livre' : '${ind.availableBeds} livres',
            ind.availableBeds / ind.totalBeds,
            C.statusNormal,
          ),
        ] else
          Text(ind.bedSummary, style: const TextStyle(color: C.muted)),
        const SizedBox(height: 8),
        Row(children: [
          _stat('PREV. 7 DIAS', fmtOccupancy(forecast.estimatedRate), occupancyStatusColor(forecast.estimatedRate)),
          _stat(
            'TENDÊNCIA',
            ind.hasOccupancyData ? fmtSignedPercent(municipality.trendPercent) : '—',
            ind.hasOccupancyData
                ? (municipality.trendPercent > 0 ? C.statusCritical : C.statusNormal)
                : C.muted,
          ),
          _stat('RECEPTORES', '${receivers.length}', C.green),
        ]),
        const SizedBox(height: 16),
        const Text('Receptores elegíveis na janela projetada (RN-07)', style: TextStyle(fontWeight: FontWeight.w700)),
        const SizedBox(height: 6),
        if (s.loadingSubView)
          const Text('Consultando receptores…', style: TextStyle(color: C.muted, fontSize: 12))
        else if (receivers.isEmpty)
          const Padding(
            padding: EdgeInsets.symmetric(vertical: 8),
            child: Text(
              'Nenhum receptor com projeção em faixa Normal e folga suficiente na mesma Região de Saúde.',
              style: TextStyle(color: C.muted, fontSize: 12),
            ),
          )
        else
          for (final r in receivers)
            ListTile(
              contentPadding: EdgeInsets.zero,
              dense: true,
              title: Text(r.municipalityName, style: const TextStyle(fontWeight: FontWeight.w700)),
              subtitle: Text(
                '${fmtProjectedPressure(r.pressurePercent)} de pressão · folga de '
                '${r.safeReceptionCapacity == 1 ? '1 leito' : '${r.safeReceptionCapacity} leitos'} · ${r.flowLabel}',
                style: const TextStyle(fontSize: 12),
              ),
              trailing: Column(mainAxisAlignment: MainAxisAlignment.center, crossAxisAlignment: CrossAxisAlignment.end, children: [
                Text(fmtKm(r.distanceKm), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 12)),
                RiskPill(r.pressureStatus),
              ]),
              onTap: ind.hasOccupancyData && s.hasModule(AppModules.planning)
                  ? () => s.openSimulationForMunicipality(
                        municipality.municipalityId,
                        preferredDestinationId: r.municipalityId,
                      )
                  : null,
            ),
        const SizedBox(height: 12),
        SourceBadge(municipality.source),
        if (ind.hasOccupancyData && s.hasModule(AppModules.planning)) ...[
          const SizedBox(height: 14),
          PrimaryButton('Simular remanejamento', full: true, onPressed: () => s.openSimulationForMunicipality(municipality.municipalityId)),
        ],
        if (s.hasModule(AppModules.cities)) ...[
          const SizedBox(height: 8),
          SizedBox(
            width: double.infinity,
            child: GhostButton('Abrir diagnóstico municipal', icon: Icons.apartment_outlined, onPressed: () => s.go(PageId.cities)),
          ),
        ],
      ]),
    );
  }

  Widget _bar(String label, String valueLabel, double ratio, Color c) => Padding(
        padding: const EdgeInsets.only(bottom: 12),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            Expanded(child: Text(label, overflow: TextOverflow.ellipsis, style: const TextStyle(color: C.muted))),
            const SizedBox(width: 8),
            Text(valueLabel, style: const TextStyle(fontWeight: FontWeight.w700)),
          ]),
          const SizedBox(height: 6),
          Bar(ratio, color: c),
        ]),
      );

  Widget _stat(String label, String value, Color c) => Expanded(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Eyebrow(label, color: C.muted),
          const SizedBox(height: 4),
          Text(value, style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800, color: c)),
        ]),
      );
}

class _LegendItem extends StatelessWidget {
  final Color color;
  final String text;
  const _LegendItem(this.color, this.text);
  @override
  Widget build(BuildContext context) => Row(mainAxisSize: MainAxisSize.min, children: [
        Container(width: 10, height: 10, decoration: BoxDecoration(color: color, borderRadius: BorderRadius.circular(3))),
        const SizedBox(width: 5),
        Text(text, style: const TextStyle(fontSize: 12, color: C.muted)),
      ]);
}
