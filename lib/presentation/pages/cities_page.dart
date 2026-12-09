import 'package:material_ui/material_ui.dart';

import '../../app/navigation.dart';
import '../../app/state.dart';
import '../metric_format.dart';
import '../widgets/common.dart';
import '../widgets/territory_widgets.dart';

class CitiesPage extends StatelessWidget {
  const CitiesPage({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    return LocalTerritory(
      builder: (data) {
        final city = data.city(state.territoryCode);
        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            PageHeading(
              eyebrow: 'PERFIL MUNICIPAL',
              title: city.name,
              subtitle: '${city.region} · IBGE ${city.code}',
              trailing: LinkButton('Ver no mapa', () => state.go(PageId.map)),
            ),
            Panel(
              child: MunicipalityPicker(
                data: data,
                selected: city.code,
                onChanged: state.selectTerritory,
              ),
            ),
            const SizedBox(height: 16),
            ResponsiveGrid(
              minItemWidth: 200,
              children: [
                StatTile(
                  label: 'INTERNAÇÕES SUS',
                  value: metricValue(city.admissions[data.month]),
                  foot: data.month,
                ),
                StatTile(
                  label: 'LEITOS SUS',
                  value: metricValue(city.beds),
                  foot: data.month,
                ),
                StatTile(
                  label: 'EQUIPAMENTOS SUS',
                  value: metricValue(city.equipment),
                  foot: data.month,
                ),
              ],
            ),
            const SizedBox(height: 16),
            SizedBox(
              width: double.infinity,
              child: Panel(
                child: Column(
                  children: [
                    const PanelHead(
                      'Histórico de internações SUS',
                      subtitle: 'Município do hospital · — indica ausência de registro',
                    ),
                    for (final month in data.months.reversed)
                      ListTile(
                        dense: true,
                        title: Text(month),
                        trailing: Text(metricValue(city.admissions[month])),
                      ),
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
