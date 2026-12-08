import 'package:flutter/material.dart';
import '../theme.dart';
import '../widgets/common.dart';

class DataPage extends StatefulWidget {
  const DataPage({super.key});
  @override
  State<DataPage> createState() => _DataPageState();
}

class _DataPageState extends State<DataPage> {
  String query = '';
  static const rows = [
    ['CNES', 'Estrutura e capacidade', 'Mensal', '94%', 'Estimado', 'Completo'],
    ['SIH/SUS', 'Internações hospitalares', 'Mensal', '89%', 'Simulado', 'Completo'],
    ['SIA/SUS', 'Produção ambulatorial', 'Mensal', '86%', 'Simulado', 'Parcial'],
    ['SIM', 'Mortalidade', 'Anual', '92%', 'Simulado', 'Completo'],
    ['e-Gestor', 'Atenção primária', 'Quadrimestral', '78%', 'Estimado', 'Parcial'],
  ];
  static const headers = ['FONTE POTENCIAL', 'CONJUNTO', 'PERÍODO', 'COMPLETUDE', 'TIPO NO PROTÓTIPO', 'STATUS'];

  @override
  Widget build(BuildContext context) {
    final q = query.toLowerCase();
    final filtered = rows.where((r) => q.isEmpty || r.any((x) => x.toLowerCase().contains(q))).toList();
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      const PageHeading(eyebrow: 'GOVERNANÇA E TRANSPARÊNCIA', title: 'Dados e indicadores', subtitle: 'Entenda a origem, atualização e confiabilidade de cada informação.', trailing: GhostButton('Dicionário de dados')),
      Panel(
        color: C.cream,
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Container(padding: const EdgeInsets.all(10), decoration: BoxDecoration(color: C.green, borderRadius: BorderRadius.circular(10)), child: const Icon(Icons.storage_outlined, color: Colors.white)),
          const SizedBox(width: 14),
          const Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('Base integralmente demonstrativa', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
            SizedBox(height: 4),
            Text('Este protótipo não possui integração ativa com DATASUS ou sistemas do SUS. Os registros abaixo descrevem fontes potenciais para uma futura implantação; todos os valores exibidos no produto são simulados.',
                style: TextStyle(color: C.muted, height: 1.45)),
          ])),
        ]),
      ),
      const SizedBox(height: 16),
      const ResponsiveGrid(minItemWidth: 220, children: [
        StatTile(label: 'INDICADORES CATALOGADOS', value: '48', foot: '32 completos · 16 parciais'),
        StatTile(label: 'ÚLTIMA ATUALIZAÇÃO SIMULADA', value: '14 mai', foot: 'ciclo demonstrativo'),
        StatTile(label: 'COBERTURA TEMPORAL', value: '24 meses', foot: 'jan 2023 — dez 2024'),
        StatTile(label: 'CONFIANÇA MÉDIA DO MODELO', value: '87%', foot: 'varia por indicador'),
      ]),
      const SizedBox(height: 16),
      Panel(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        PanelHead('Catálogo de fontes potenciais', subtitle: 'Status e qualidade esperada para uma implementação futura',
            trailing: SizedBox(
              width: 220,
              child: TextField(
                onChanged: (v) => setState(() => query = v),
                decoration: InputDecoration(
                  isDense: true, hintText: 'Buscar indicador...', prefixIcon: const Icon(Icons.search, size: 18),
                  border: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: const BorderSide(color: C.line)),
                  enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: const BorderSide(color: C.line)),
                ),
              ),
            )),
        LayoutBuilder(builder: (context, c) {
          if (c.maxWidth < 700) {
            // Mobile: cartões com rótulo/valor (como o data-label do CSS original).
            return Column(children: [
              for (final r in filtered)
                Container(
                  margin: const EdgeInsets.only(bottom: 10),
                  padding: const EdgeInsets.all(14),
                  decoration: BoxDecoration(border: Border.all(color: C.line), borderRadius: BorderRadius.circular(12)),
                  child: Column(children: [
                    for (var i = 0; i < r.length; i++)
                      Padding(
                        padding: const EdgeInsets.symmetric(vertical: 3),
                        child: Row(children: [
                          Expanded(child: Text(headers[i], style: const TextStyle(fontSize: 11, color: C.muted))),
                          i == 5 ? _status(r[i]) : Text(r[i], style: TextStyle(fontWeight: i == 0 ? FontWeight.w700 : FontWeight.normal)),
                        ]),
                      ),
                  ]),
                ),
            ]);
          }
          return Table(
            columnWidths: const {0: FlexColumnWidth(1), 1: FlexColumnWidth(2), 2: FlexColumnWidth(1.2), 3: FlexColumnWidth(1), 4: FlexColumnWidth(1.3), 5: FlexColumnWidth(1)},
            defaultVerticalAlignment: TableCellVerticalAlignment.middle,
            children: [
              TableRow(
                decoration: const BoxDecoration(border: Border(bottom: BorderSide(color: C.line))),
                children: [for (final h in headers) Padding(padding: const EdgeInsets.symmetric(vertical: 10), child: Text(h, style: const TextStyle(fontSize: 11, color: C.muted, letterSpacing: 1)))],
              ),
              for (final r in filtered)
                TableRow(
                  decoration: const BoxDecoration(border: Border(bottom: BorderSide(color: C.line))),
                  children: [
                    for (var i = 0; i < r.length; i++)
                      Padding(
                        padding: const EdgeInsets.symmetric(vertical: 14),
                        child: i == 5 ? Align(alignment: Alignment.centerLeft, child: _status(r[i])) : Text(r[i], style: TextStyle(fontWeight: i == 0 ? FontWeight.w700 : FontWeight.normal)),
                      ),
                  ],
                ),
            ],
          );
        }),
        if (filtered.isEmpty) const Padding(padding: EdgeInsets.all(20), child: Center(child: Text('Nenhum indicador encontrado.', style: TextStyle(color: C.muted)))),
      ])),
      const SizedBox(height: 16),
      const ResponsiveGrid(minItemWidth: 300, children: [
        _Method(Icons.check, 'Observado × estimado', 'Cada indicador deve ser rotulado por sua natureza. Neste protótipo, todos são simulados ou estimados.'),
        _Method(Icons.trending_up_rounded, 'Confiabilidade preditiva', 'Intervalos de incerteza aumentam com o horizonte e variam conforme volume e completude.'),
        _Method(Icons.schedule, 'Defasagem das fontes', 'Uma implantação real deverá respeitar os diferentes ciclos de consolidação de cada sistema.'),
      ]),
    ]);
  }

  Widget _status(String s) {
    final ok = s == 'Completo';
    final c = ok ? C.green2 : C.amber;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 3),
      decoration: BoxDecoration(color: c.withValues(alpha: .14), borderRadius: BorderRadius.circular(20)),
      child: Text(s, style: TextStyle(color: c, fontSize: 12, fontWeight: FontWeight.w700)),
    );
  }
}

class _Method extends StatelessWidget {
  final IconData icon;
  final String title, text;
  const _Method(this.icon, this.title, this.text);
  @override
  Widget build(BuildContext context) => Panel(
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Icon(icon, color: C.orange),
          const SizedBox(width: 12),
          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(title, style: const TextStyle(fontWeight: FontWeight.w700)),
            const SizedBox(height: 4),
            Text(text, style: const TextStyle(color: C.muted, height: 1.45)),
          ])),
        ]),
      );
}
