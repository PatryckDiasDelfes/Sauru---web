import 'package:material_ui/material_ui.dart';

import '../../data/territory_repository.dart';
import '../../domain/territory.dart';
import '../metric_format.dart';
import '../widgets/common.dart';
import '../widgets/territory_widgets.dart';

class DataPage extends StatefulWidget {
  const DataPage({super.key});

  @override
  State<DataPage> createState() => _DataPageState();
}

class _DataPageState extends State<DataPage> {
  late final _data = _loadData();
  String _selectedCode = '420930';

  Future<(TerritoryData, List<CatalogSource>)> _loadData() async =>
      (await localTerritoryData, await localCatalog);

  @override
  Widget build(BuildContext context) {
    return FutureBuilder<(TerritoryData, List<CatalogSource>)>(
      future: _data,
      builder: (context, snapshot) {
        if (snapshot.hasError) {
          return const Text('Não foi possível carregar a base local.');
        }
        final data = snapshot.data;
        if (data == null) {
          return const Center(child: CircularProgressIndicator());
        }

        final (territory, sources) = data;
        final selected = territory.city(_selectedCode);
        final admissions = selected.admissions;
        final months = admissions.keys.toList()..sort();
        final reference = territory.month;

        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            PageHeading(
              eyebrow: 'BASE LOCAL · DESAFIO 11',
              title: 'Dados e indicadores',
              subtitle:
                  '${territory.cities.length} municípios de Santa Catarina · '
                  '${territory.firstMonth} a $reference',
            ),
            const Note(
              strong: 'Dados históricos do SUS.',
              text:
                  'Internações por município do hospital (SIH/SUS). '
                  'Leitos e equipamentos vinculados ao SUS (CNES). '
                  'As competências recentes do SIH foram excluídas por defasagem.',
            ),
            Panel(
              child: MunicipalityPicker(
                data: territory,
                selected: selected.code,
                onChanged: (value) => setState(() => _selectedCode = value),
              ),
            ),
            const SizedBox(height: 16),
            ResponsiveGrid(
              minItemWidth: 220,
              children: [
                StatTile(
                  label: 'INTERNAÇÕES SUS',
                  value: metricValue(admissions[reference]),
                  foot: reference,
                ),
                StatTile(
                  label: 'LEITOS SUS',
                  value: metricValue(selected.beds),
                  foot: reference,
                ),
                StatTile(
                  label: 'EQUIPAMENTOS SUS',
                  value: metricValue(selected.equipment),
                  foot: reference,
                ),
              ],
            ),
            const SizedBox(height: 16),
            Panel(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  PanelHead(
                    'Histórico de internações SUS',
                    subtitle: selected.region,
                  ),
                  if (months.isEmpty)
                    const Text('Sem registros nesta série municipal.'),
                  for (final month in months.reversed)
                    ListTile(
                      dense: true,
                      contentPadding: EdgeInsets.zero,
                      title: Text(month),
                      trailing: Text(metricValue(admissions[month])),
                    ),
                ],
              ),
            ),
            const SizedBox(height: 16),
            Panel(
              child: ExpansionTile(
                title: Text(
                  'Catálogo da base local · ${sources.length} fontes',
                ),
                subtitle: const Text('Registros e campos do kit original'),
                children: [
                  for (final source in sources)
                    ListTile(
                      title: Text(source.file),
                      subtitle: Text(source.columns.join(', ')),
                      trailing: Text(metricValue(source.records)),
                    ),
                ],
              ),
            ),
          ],
        );
      },
    );
  }
}
