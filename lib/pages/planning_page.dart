import 'dart:convert';
import 'dart:math' as math;

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../state.dart';
import '../territory_data.dart';
import '../widgets/common.dart';

class PlanningPage extends StatefulWidget {
  const PlanningPage({super.key});

  @override
  State<PlanningPage> createState() => _PlanningPageState();
}

class _PlanningPageState extends State<PlanningPage> {
  static final _inputs = rootBundle.loadString('assets/planejamento_sc.json').then(
    (source) => jsonDecode(source) as Map<String, dynamic>,
  );
  int _requested = 20;

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    return LocalTerritory(builder: (data) => FutureBuilder(
      future: _inputs,
      builder: (context, snapshot) {
        if (snapshot.hasError) return const Text('Não foi possível carregar os dados de planejamento.');
        final inputs = snapshot.data;
        if (inputs == null) return const Center(child: CircularProgressIndicator());
        if (inputs['month'] != data.month) {
          return const Text('As competências da base de planejamento e dos indicadores divergem.');
        }
        final origin = data.city(state.territoryCode);
        final distances = ((inputs['distances'] as Map)[origin.code] as Map);
        final flows = ((inputs['flows'] as Map)[origin.code] as Map);
        final admissions = origin.admissions[data.month] ?? 0;
        final patientDays = origin.patientDays ?? 0;
        final days = DateTime.parse('${data.month}-01');
        final daysInMonth = DateTime(days.year, days.month + 1, 0).day;
        final hasOriginData = admissions > 0 && patientDays > 0;
        final targets = <_Destination>[];
        if (hasOriginData) {
          for (final city in data.cities) {
            final distance = distances[city.code] as num?;
            final beds = city.beds;
            final used = city.patientDays;
            if (city.code == origin.code || distance == null || beds == null || used == null) continue;
            final free = math.max(0, beds * daysInMonth - used);
            final limit = math.min(admissions, free * admissions ~/ patientDays);
            if (limit == 0) continue;
            targets.add(_Destination(city.name, distance, limit, flows[city.code] as int?));
          }
          targets.sort((a, b) {
            final comparison = a.distance.compareTo(b.distance);
            return comparison != 0 ? comparison : a.name.compareTo(b.name);
          });
        }
        return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          PageHeading(
            eyebrow: 'SIH/SUS · CNES · BASE LOCAL',
            title: 'Planejamento operacional',
            subtitle: 'Cenário mensal de redistribuição · ${data.month}',
          ),
          Panel(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            const PanelHead('Município de origem'),
            MunicipalityPicker(data: data, selected: origin.code, onChanged: state.selectTerritory),
            if (hasOriginData) ...[
              const SizedBox(height: 12),
              Text('Internações a considerar: ${math.min(_requested, admissions)}'),
              Slider(
                min: 1,
                max: math.max(2, admissions).toDouble(),
                value: math.min(_requested, admissions).toDouble(),
                divisions: math.max(1, admissions - 1),
                onChanged: admissions == 1 ? null : (value) => setState(() => _requested = value.round()),
              ),
              Text('Permanência média na origem: ${(patientDays / admissions).toStringAsFixed(1)} dias'),
            ],
          ])),
          const SizedBox(height: 16),
          Panel(child: Column(children: [
            const PanelHead('Destinos com margem estimada', subtitle: 'Ordenados pela distância em linha reta entre sedes'),
            if (!hasOriginData)
              const Text('A origem precisa ter internações e pacientes-dia registrados na competência.')
            else if (targets.isEmpty)
              const Text('Sem destinos com dados suficientes e margem positiva.')
            else
              for (final target in targets.take(10))
                ListTile(
                  contentPadding: EdgeInsets.zero,
                  title: Text(target.name),
                  subtitle: Text(
                    '${target.distance.toStringAsFixed(1)} km · Fluxo observado: ${metricValue(target.flow)}',
                  ),
                  trailing: Text('${metricValue(math.min(_requested, target.limit))} / ${metricValue(target.limit)}'),
                ),
            if (targets.isNotEmpty)
              const Text('Internações no cenário / limite estimado por destino. Cada destino é uma alternativa independente.'),
          ])),
          const SizedBox(height: 16),
          const Note(
            strong: 'Cenário exploratório com dados históricos.',
            text: 'A margem usa leitos SUS × dias do mês menos pacientes-dia observados. '
                'O limite usa a permanência média da origem. O fluxo observado conta internações '
                'por residência na origem e hospital no destino. O cenário exige avaliação da regulação, '
                'do transporte e da disponibilidade assistencial.',
          ),
        ]);
      },
    ));
  }
}

class _Destination {
  const _Destination(this.name, this.distance, this.limit, this.flow);

  final String name;
  final num distance;
  final int limit;
  final int? flow;
}
