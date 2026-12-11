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
    final detail = s.municipalityDetail;
    final municipalities = s.municipalities;

    if (detail == null) {
      return EmptyPanel(
        title: s.loadingSubView ? 'Carregando diagnóstico municipal' : 'Diagnóstico municipal indisponível',
        message: s.loadingSubView
            ? 'Consultando capacidade, internações e fluxos regionais.'
            : 'Confira se os dados do recorte selecionado foram carregados.',
      );
    }

    final mun = detail.municipality;
    final current = mun.currentIndicator;
    final icu = detail.adultIcuIndicator;
    final clin = detail.clinicalIndicator;

    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Padding(
        padding: const EdgeInsets.only(bottom: 20),
        child: Wrap(
          alignment: WrapAlignment.spaceBetween,
          crossAxisAlignment: WrapCrossAlignment.end,
          spacing: 16,
          runSpacing: 12,
          children: [
            Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
              const Eyebrow('DIAGNÓSTICO MUNICIPAL (RN-01 · RN-02)'),
              const SizedBox(height: 6),
              Wrap(spacing: 10, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
                Text(mun.name, style: Theme.of(context).textTheme.headlineMedium),
                if (current.hasOccupancyData) RiskPill(current.status),
                if (detail.simulated) const SimulatedBadge(),
              ]),
              const SizedBox(height: 4),
              Text(
                'IBGE ${mun.ibgeCode} · CIR ${mun.healthRegionName} (${mun.healthRegionId}) · ${mun.macroRegionName}',
                style: const TextStyle(color: C.muted),
              ),
            ]),
            if (municipalities.isNotEmpty)
              SelectDropdown(
                label: 'Município',
                value: mun.municipalityId,
                options: [for (final m in municipalities) SelectOption(m.municipalityId, m.name)],
                onChanged: s.setSelectedMunicipality,
              ),
          ],
        ),
      ),
      Panel(
        padding: const EdgeInsets.all(24),
        child: Wrap(spacing: 28, runSpacing: 20, crossAxisAlignment: WrapCrossAlignment.center, children: [
          PressureRing(current.estimatedRate),
          ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 560),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Eyebrow('LEITURA EXECUTIVA', color: C.muted),
              const SizedBox(height: 6),
              Text(
                'Rede hospitalar de ${mun.name}',
                style: Theme.of(context).textTheme.titleMedium?.copyWith(fontSize: 18),
              ),
              const SizedBox(height: 6),
              Text(
                '${BedTypes.label(current.bedType)} · ${current.bedSummary}. '
                '${current.hasOccupancyData ? 'A estimativa mensal usa as diárias do SIH/SUS e os leitos do CNES. ' : ''}'
                'Previsão de 7 dias de ${detail.forecastAdmissions7d} internações, com ocupação '
                '${mun.forecast7dIndicator.hasOccupancyData ? 'projetada em ${fmtOccupancy(mun.forecast7dIndicator.estimatedRate)}' : 'indisponível'} '
                '(cálculo de ${fmtDateTimePtBr(detail.calculatedAt)}).',
                style: const TextStyle(color: C.muted, height: 1.45),
              ),
              const SizedBox(height: 10),
              Wrap(spacing: 8, runSpacing: 6, children: [
                SourceBadge(detail.source),
                if (detail.simulated) const SimulatedBadge(),
              ]),
            ]),
          ),
          if (current.hasOccupancyData && s.hasModule(AppModules.planning))
            PrimaryButton(
              'Simular remanejamento',
              onPressed: () => s.openSimulationForMunicipality(mun.municipalityId),
            ),
        ]),
      ),
      const SizedBox(height: 16),
      ResponsiveGrid(minItemWidth: 240, children: [
        _Resource(
          Icons.monitor_heart_outlined,
          'UTI Adulto (CNES)',
          fmtOccupancy(icu.estimatedRate),
          icu.bedSummary,
          occupancyStatusColor(icu.estimatedRate),
        ),
        _Resource(
          Icons.bed_outlined,
          'Leitos Clínicos (CNES)',
          fmtOccupancy(clin.estimatedRate),
          clin.bedSummary,
          occupancyStatusColor(clin.estimatedRate),
        ),
        _Resource(
          Icons.swap_horiz_rounded,
          'Fluxo SIH/SUS no mês',
          '${fmtInt(detail.inboundFlowMonth)} / ${fmtInt(detail.outboundFlowMonth)}',
          'Recebidos de fora / Enviados a outros municípios',
          C.green,
        ),
        _Resource(
          Icons.people_outline,
          'População (IBGE)',
          fmtInt(mun.population),
          '${fmtInt(mun.monthlyAdmissions)} internações em ${s.referenceMonthLabel}',
          C.green2,
        ),
      ]),
      const SizedBox(height: 16),
      SplitRow(
        left: Panel(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            const PanelHead('Composição da demanda (CID-10)', subtitle: 'Internações mensais agregadas · SIH/SUS'),
            if (detail.demandComposition.isEmpty)
              const Text('Sem distribuição por capítulo CID-10 para esta competência.', style: TextStyle(color: C.muted))
            else
              for (final item in detail.demandComposition)
                Padding(
                  padding: const EdgeInsets.only(bottom: 12),
                  child: LayoutBuilder(builder: (context, c) {
                    final countLabel = '${fmtInt(item.admissions)} (${fmtPercent(item.sharePercent)})';
                    final chapterLabel = 'Cap. ${item.chapter} · ${item.description}';
                    if (c.maxWidth < 460) {
                      return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text(chapterLabel, style: const TextStyle(fontSize: 13, height: 1.3)),
                        const SizedBox(height: 3),
                        Text(countLabel, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 12, color: C.green2)),
                        const SizedBox(height: 5),
                        Bar(item.sharePercent / 100.0, color: C.green2),
                      ]);
                    }
                    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Row(children: [
                        Expanded(
                          child: Text(
                            chapterLabel,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(fontSize: 13),
                          ),
                        ),
                        const SizedBox(width: 8),
                        Text(
                          countLabel,
                          style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 12),
                        ),
                      ]),
                      const SizedBox(height: 5),
                      Bar(item.sharePercent / 100.0, color: C.green2),
                    ]);
                  }),
                ),
          ]),
        ),
        right: Panel(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            PanelHead(
              'Hospitais cadastrados (CNES)',
              subtitle: 'Ocupação estimada pelo rateio municipal conforme os leitos SUS de cada hospital.',
              trailing: const SourceBadge('CNES + SIH/SUS'),
            ),
            if (mun.hospitals.isEmpty)
              const Text('Nenhum estabelecimento com leitos SUS deste tipo cadastrado.', style: TextStyle(color: C.muted))
            else
              for (final h in mun.hospitals)
                Container(
                  padding: const EdgeInsets.symmetric(vertical: 12),
                  decoration: const BoxDecoration(border: Border(bottom: BorderSide(color: C.line))),
                  child: Row(children: [
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text(h.name, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
                        Text(
                          'CNES ${h.cnes} · ${h.currentIndicator.bedSummary}',
                          style: const TextStyle(color: C.muted, fontSize: 12),
                        ),
                      ]),
                    ),
                    Text(
                      fmtOccupancy(h.currentIndicator.estimatedRate),
                      style: TextStyle(
                        fontWeight: FontWeight.w800,
                        color: occupancyStatusColor(h.currentIndicator.estimatedRate),
                      ),
                    ),
                    if (h.currentIndicator.hasOccupancyData) ...[
                      const SizedBox(width: 10),
                      RiskPill(h.currentIndicator.status),
                    ],
                  ]),
                ),
          ]),
        ),
      ),
    ]);
  }
}

class _Resource extends StatelessWidget {
  final IconData icon;
  final String label, value, foot;
  final Color accent;
  const _Resource(this.icon, this.label, this.value, this.foot, this.accent);
  @override
  Widget build(BuildContext context) => Panel(
        child: Row(children: [
          Container(
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(color: accent.withValues(alpha: .10), borderRadius: BorderRadius.circular(10)),
            child: Icon(icon, color: accent),
          ),
          const SizedBox(width: 14),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(label, style: const TextStyle(color: C.muted, fontSize: 12)),
              Text(value, style: TextStyle(fontSize: 20, fontWeight: FontWeight.w800, color: accent)),
              Text(foot, style: const TextStyle(color: C.muted, fontSize: 11)),
            ]),
          ),
        ]),
      );
}
