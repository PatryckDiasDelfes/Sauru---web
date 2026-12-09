import 'package:material_ui/material_ui.dart';

import '../../app/state.dart';
import '../../domain/forecast.dart';
import '../metric_format.dart';
import '../widgets/common.dart';
import '../widgets/territory_widgets.dart';

class ForecastsPage extends StatefulWidget {
  const ForecastsPage({super.key});

  @override
  State<ForecastsPage> createState() => _ForecastsPageState();
}

class _ForecastsPageState extends State<ForecastsPage> {
  int _horizon = 3;

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    return LocalTerritory(
      builder: (data) {
        final city = data.city(state.territoryCode);
        final months = data.months;
        final (observed, forecast, error) = estimateAdmissions(
          city,
          months,
          data.month,
        );
        final month = DateTime.parse('${data.month}-01');

        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            PageHeading(
              eyebrow: 'SIH/SUS · BASE LOCAL',
              title: 'Previsões assistenciais',
              subtitle:
                  'Internações mensais por município do hospital · base até ${data.month}',
            ),
            SplitRow(
              left: Panel(
                child: MunicipalityPicker(
                  data: data,
                  selected: city.code,
                  onChanged: state.selectTerritory,
                ),
              ),
              right: Panel(
                child: DropdownButton<int>(
                  isExpanded: true,
                  value: _horizon,
                  items: [
                    for (final n in [1, 3, 6])
                      DropdownMenuItem(
                        value: n,
                        child: Text(n == 1 ? '1 mês' : '$n meses'),
                      ),
                  ],
                  onChanged: (value) {
                    if (value != null) setState(() => _horizon = value);
                  },
                ),
              ),
            ),
            const SizedBox(height: 16),
            ResponsiveGrid(
              minItemWidth: 220,
              children: [
                StatTile(
                  label: 'ÚLTIMO MÊS OBSERVADO',
                  value: metricValue(observed),
                  foot: data.month,
                ),
                StatTile(
                  label: 'ESTIMATIVA MENSAL',
                  value: metricValue(forecast),
                  foot: 'Média dos três últimos meses',
                ),
                StatTile(
                  label: 'ERRO NO ÚLTIMO MÊS',
                  value: metricValue(error),
                  foot: 'Estimativa feita com os três meses anteriores',
                ),
              ],
            ),
            const SizedBox(height: 16),
            SplitRow(
              left: Panel(
                child: Column(
                  children: [
                    const PanelHead('Histórico observado'),
                    for (final period in months.reversed)
                      ListTile(
                        dense: true,
                        title: Text(period),
                        trailing: Text(metricValue(city.admissions[period])),
                      ),
                  ],
                ),
              ),
              right: Panel(
                child: Column(
                  children: [
                    PanelHead(
                      'Estimativa após ${data.month}',
                      subtitle: city.name,
                    ),
                    if (forecast == null)
                      const Text(
                        'O município precisa ter registros nos três últimos meses para gerar uma estimativa.',
                      )
                    else
                      for (var i = 1; i <= _horizon; i++)
                        ListTile(
                          dense: true,
                          title: Text(
                            _monthLabel(DateTime(month.year, month.month + i)),
                          ),
                          trailing: Text(metricValue(forecast)),
                        ),
                  ],
                ),
              ),
            ),
            const SizedBox(height: 16),
            const Note(
              strong: 'Estimativa de referência.',
              text:
                  'A média móvel permanece constante no horizonte escolhido. '
                  'As datas seguem a última competência local e o erro compara apenas um mês histórico.',
            ),
          ],
        );
      },
    );
  }

  String _monthLabel(DateTime value) =>
      '${value.year}-${value.month.toString().padLeft(2, '0')}';
}
