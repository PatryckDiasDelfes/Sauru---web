import 'package:flutter/material.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/common.dart';

class DataPage extends StatefulWidget {
  const DataPage({super.key});
  @override
  State<DataPage> createState() => _DataPageState();
}

class _DataPageState extends State<DataPage> {
  String _query = '';

  static const _headers = ['FONTE', 'CONJUNTO', 'PERÍODO', 'VALIDAÇÃO', 'REGISTROS', 'STATUS'];

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final gov = s.governance;
    final decisions = s.decisions.isNotEmpty ? s.decisions : (gov?.recentDecisions ?? const <TransferDecisionRecord>[]);

    if (gov == null) {
      return EmptyPanel(
        title: s.loadingSubView ? 'Carregando governança e transparência' : 'Governança indisponível',
        message: s.loadingSubView ? 'Consultando cargas de dados no PostgreSQL.' : 'Confira o estado da carga.',
      );
    }

    final coverage = gov.coverage;
    final q = _query.trim().toLowerCase();
    final filtered = gov.sources.where((item) {
      if (q.isEmpty) return true;
      return item.source.toLowerCase().contains(q) ||
          item.dataset.toLowerCase().contains(q) ||
          item.kind.toLowerCase().contains(q) ||
          (item.sourceReference?.toLowerCase().contains(q) ?? false);
    }).toList();

    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      const PageHeading(
        eyebrow: 'GOVERNANÇA E TRANSPARÊNCIA (RN-10)',
        title: 'Dados e indicadores',
        subtitle: 'Origem das cargas, cobertura do recorte e histórico de decisões simuladas.',
        trailing: SourceBadge('CNES · SIH/SUS · IBGE'),
      ),
      Panel(
        color: C.cream,
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Container(
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(color: C.green, borderRadius: BorderRadius.circular(10)),
            child: const Icon(Icons.verified_user_outlined, color: Colors.white),
          ),
          const SizedBox(width: 14),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Text('Transparência e proteção de dados (RN-10)', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
              const SizedBox(height: 4),
              Text(gov.transparencyNotice, style: const TextStyle(color: C.muted, height: 1.45)),
            ]),
          ),
        ]),
      ),
      const SizedBox(height: 16),
      if (coverage != null) ...[
        Note(
          key: const Key('demo_data_coverage'),
          strong: coverage.meetsMinimumCoverage
              ? 'Cobertura mínima da demonstração disponível'
              : 'Cobertura incompleta para a demonstração',
          text: 'CIR ${coverage.regionId} · ${fmtMonthLabel(coverage.referenceMonth)} · ${BedTypes.label(coverage.bedType)}. '
              '${coverage.municipalitiesWithBedsAndAdmissions} de ${coverage.registeredMunicipalities} municípios com leitos SUS e dados de internação. '
              '${coverage.hasRegionalFlow ? 'Há fluxo histórico entre esses municípios.' : 'Falta fluxo histórico entre esses municípios.'}',
          warning: !coverage.meetsMinimumCoverage,
        ),
        const SizedBox(height: 16),
      ],
      ResponsiveGrid(minItemWidth: 220, children: [
        StatTile(
          label: 'REGISTROS CARREGADOS',
          value: fmtInt(gov.totalLoadedRecords),
          foot: 'bases agregadas de Santa Catarina',
          valueColor: C.green,
        ),
        StatTile(
          label: 'CONJUNTOS IMPORTADOS',
          value: '${gov.sources.length}',
          foot: 'CNES, SIH/SUS, IBGE e referências',
        ),
        StatTile(
          label: 'COMPETÊNCIA BASE',
        value: s.referenceMonthLabel,
        foot: 'mês fechado de referência',
        ),
        StatTile(
          label: 'ÚLTIMA CARGA',
          value: gov.lastLoadedAt != null ? fmtDateTimePtBr(gov.lastLoadedAt!).split(' ').first : 'Sem carga',
          foot: gov.lastLoadedAt != null ? fmtDateTimePtBr(gov.lastLoadedAt!) : 'PostgreSQL operacional',
        ),
      ]),
      const SizedBox(height: 16),
      Panel(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          PanelHead(
            'Catálogo de conjuntos importados',
            subtitle: 'Fonte de referência, origem declarada e contagem por conjunto',
            trailing: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 260),
              child: TextField(
                onChanged: (v) => setState(() => _query = v),
                decoration: InputDecoration(
                  isDense: true,
                  hintText: 'Filtrar fonte...',
                  prefixIcon: const Icon(Icons.search, size: 18),
                  border: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: const BorderSide(color: C.line)),
                  enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: const BorderSide(color: C.line)),
                ),
              ),
            ),
          ),
          LayoutBuilder(builder: (context, c) {
            if (c.maxWidth < 720) {
              return Column(children: [
                for (final item in filtered)
                  Container(
                    margin: const EdgeInsets.only(bottom: 10),
                    padding: const EdgeInsets.all(14),
                    decoration: BoxDecoration(border: Border.all(color: C.line), borderRadius: BorderRadius.circular(12)),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Row(children: [
                        Expanded(child: Text(item.source, style: const TextStyle(fontWeight: FontWeight.w800))),
                        const SizedBox(width: 8),
                        _statusPill(item.status),
                      ]),
                      const SizedBox(height: 4),
                      Text(item.dataset, style: const TextStyle(fontSize: 13)),
                      _originDetails(item),
                      const SizedBox(height: 4),
                      Text(
                        '${item.period} · ${item.completeness} · ${fmtInt(item.recordCount)} registros',
                        style: const TextStyle(color: C.muted, fontSize: 12),
                      ),
                    ]),
                  ),
              ]);
            }
            return Table(
              columnWidths: const {
                0: FlexColumnWidth(1.1),
                1: FlexColumnWidth(2.2),
                2: FlexColumnWidth(1.3),
                3: FlexColumnWidth(1.0),
                4: FlexColumnWidth(1.1),
                5: FlexColumnWidth(1.0),
              },
              defaultVerticalAlignment: TableCellVerticalAlignment.middle,
              children: [
                TableRow(
                  decoration: const BoxDecoration(border: Border(bottom: BorderSide(color: C.line))),
                  children: [
                    for (final h in _headers)
                      Padding(
                        padding: const EdgeInsets.symmetric(vertical: 10),
                        child: Text(h, style: const TextStyle(fontSize: 11, color: C.muted, letterSpacing: 1)),
                      ),
                  ],
                ),
                for (final item in filtered)
                  TableRow(
                    decoration: const BoxDecoration(border: Border(bottom: BorderSide(color: C.line))),
                    children: [
                      Padding(padding: const EdgeInsets.symmetric(vertical: 12), child: Text(item.source, style: const TextStyle(fontWeight: FontWeight.w700))),
                      Padding(
                        padding: const EdgeInsets.symmetric(vertical: 12),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [Text(item.dataset), _originDetails(item)],
                        ),
                      ),
                      Padding(padding: const EdgeInsets.symmetric(vertical: 12), child: Text(item.period)),
                      Padding(padding: const EdgeInsets.symmetric(vertical: 12), child: Text(item.completeness)),
                      Padding(padding: const EdgeInsets.symmetric(vertical: 12), child: Text(fmtInt(item.recordCount))),
                      Padding(padding: const EdgeInsets.symmetric(vertical: 12), child: Align(alignment: Alignment.centerLeft, child: _statusPill(item.status))),
                    ],
                  ),
              ],
            );
          }),
          if (filtered.isEmpty)
            Padding(
              padding: const EdgeInsets.all(20),
              child: Center(
                child: Text(
                  gov.sources.isEmpty ? 'Nenhum conjunto importado.' : 'Nenhum conjunto encontrado para o filtro.',
                  style: const TextStyle(color: C.muted),
                ),
              ),
            ),
        ]),
      ),
      const SizedBox(height: 16),
      Panel(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          PanelHead(
            'Histórico de decisões de remanejamento (RN-09)',
            subtitle: 'Aprovações e recusas por competência ou janela projetada',
            trailing: const SimulatedBadge(label: 'Simulado · Auditoria'),
          ),
          if (!s.canViewDecisionHistory)
            const Note(
              warning: true,
              strong: 'Histórico restrito.',
              text: 'Seu perfil não possui a função "Consultar histórico de decisões" (transfer.history). Solicite liberação ao Gestor Regional.',
            )
          else if (decisions.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 16),
              child: Text(
                'Nenhuma decisão registrada ainda nesta sessão. Utilize a tela Planejamento para simular e aprovar ou recusar uma transferência.',
                style: TextStyle(color: C.muted),
              ),
            )
          else
            for (final d in decisions)
              Container(
                padding: const EdgeInsets.symmetric(vertical: 12),
                decoration: const BoxDecoration(border: Border(bottom: BorderSide(color: C.line))),
                child: Wrap(
                  spacing: 12,
                  runSpacing: 8,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  alignment: WrapAlignment.spaceBetween,
                  children: [
                    Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Wrap(spacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: [
                        Text('${d.originName} → ${d.destinationName}', style: const TextStyle(fontWeight: FontWeight.w700)),
                        Text('${d.bedCount} leito(s) · ${BedTypes.label(d.bedType)}', style: const TextStyle(color: C.muted, fontSize: 12)),
                        if (d.simulated) const SimulatedBadge(),
                      ]),
                      const SizedBox(height: 3),
                      Text(
                        '${d.forecastMonth == null ? 'Base ${fmtMonthLabel(d.referenceMonth)}' : 'Janela ${fmtMonthLabel(d.forecastMonth!)}'} · '
                        'Origem ${fmtProjectedPressure(d.originRateBefore)} → ${fmtProjectedPressure(d.originRateAfter)} · '
                        'Destino ${fmtProjectedPressure(d.destinationRateBefore)} → ${fmtProjectedPressure(d.destinationRateAfter)} · '
                        '${fmtKm(d.distanceKm)} · ${fmtDateTimePtBr(d.decidedAt)}',
                        style: const TextStyle(color: C.muted, fontSize: 12),
                      ),
                    ]),
                    _decisionPill(d.status),
                  ],
                ),
              ),
        ]),
      ),
    ]);
  }

  Widget _originDetails(DataSourceItem item) {
    final reference = item.sourceReference;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(item.kind, style: const TextStyle(color: C.muted, fontSize: 12)),
        if (reference != null)
          Text(reference, style: const TextStyle(color: C.muted, fontSize: 12)),
      ],
    );
  }

  Widget _statusPill(String status) {
    final ok = status.toLowerCase().contains('carreg') || status.toLowerCase().contains('complet') || status.toLowerCase().contains('ok');
    final c = ok ? C.statusNormal : C.statusAttention;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 3),
      decoration: BoxDecoration(color: c.withValues(alpha: .14), borderRadius: BorderRadius.circular(20)),
      child: Text(status, style: TextStyle(color: c, fontSize: 12, fontWeight: FontWeight.w700)),
    );
  }

  Widget _decisionPill(String status) {
    final approved = status == 'approved';
    final c = approved ? C.statusNormal : C.statusCritical;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(color: c.withValues(alpha: .14), borderRadius: BorderRadius.circular(20)),
      child: Text(
        approved ? 'Aprovada' : 'Recusada',
        style: TextStyle(color: c, fontSize: 12, fontWeight: FontWeight.w700),
      ),
    );
  }
}
