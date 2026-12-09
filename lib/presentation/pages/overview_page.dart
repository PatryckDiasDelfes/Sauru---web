import 'package:material_ui/material_ui.dart';

import '../../app/navigation.dart';
import '../../app/state.dart';
import '../metric_format.dart';
import '../widgets/common.dart';
import '../widgets/territory_widgets.dart';

class OverviewPage extends StatelessWidget {
  const OverviewPage({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    return LocalTerritory(
      builder: (data) {
        final ranked =
            data.cities
                .where((city) => city.admissions.containsKey(data.month))
                .toList()
              ..sort(
                (a, b) => b.admissions[data.month]!.compareTo(
                  a.admissions[data.month]!,
                ),
              );
        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            PageHeading(
              eyebrow: 'SANTA CATARINA',
              title: 'Visão geral da rede',
              subtitle:
                  'Indicadores históricos do SIH/SUS e CNES · ${data.month}',
              trailing: LinkButton('Ver mapa', () => state.go(PageId.map)),
            ),
            ResponsiveGrid(
              minItemWidth: 210,
              children: [
                StatTile(
                  label: 'MUNICÍPIOS',
                  value: metricValue(data.cities.length),
                  foot: 'Cadastro territorial',
                ),
                StatTile(
                  label: 'INTERNAÇÕES SUS',
                  value: metricValue(
                    data.total((city) => city.admissions[data.month]),
                  ),
                  foot: data.month,
                ),
                StatTile(
                  label: 'LEITOS SUS',
                  value: metricValue(data.total((city) => city.beds)),
                  foot: data.month,
                ),
                StatTile(
                  label: 'EQUIPAMENTOS SUS',
                  value: metricValue(data.total((city) => city.equipment)),
                  foot: data.month,
                ),
              ],
            ),
            const SizedBox(height: 16),
            SplitRow(
              left: Panel(
                child: Column(
                  children: [
                    const PanelHead(
                      'Internações SUS por mês',
                      subtitle: 'Município do hospital',
                    ),
                    for (final month in data.months.reversed)
                      ListTile(
                        dense: true,
                        title: Text(month),
                        trailing: Text(
                          metricValue(
                            data.total((city) => city.admissions[month]),
                          ),
                        ),
                      ),
                  ],
                ),
              ),
              right: Panel(
                child: Column(
                  children: [
                    PanelHead(
                      'Municípios com mais internações',
                      subtitle: data.month,
                    ),
                    for (final city in ranked.take(10))
                      ListTile(
                        title: Text(city.name),
                        subtitle: Text(city.region),
                        trailing: Text(
                          metricValue(city.admissions[data.month]),
                        ),
                        onTap: () => state.selectTerritory(
                          city.code,
                          target: PageId.cities,
                        ),
                      ),
                    LinkButton('Consultar fontes', () => state.go(PageId.data)),
                  ],
                ),
              ),
            ),
          ],
        );
      },
    );
  }
}
