import 'dart:math' as math;

import 'package:flutter/material.dart';

import '../../app/state.dart';
import '../../data/planning_repository.dart';
import '../../domain/planning.dart';
import '../metric_format.dart';
import '../widgets/common.dart';
import '../widgets/territory_widgets.dart';

class PlanningPage extends StatefulWidget {
  const PlanningPage({super.key});

  @override
  State<PlanningPage> createState() => _PlanningPageState();
}

class _PlanningPageState extends State<PlanningPage> {
  int _requested = 20;

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    return LocalTerritory(
        builder: (data) => FutureBuilder(
              future: localPlanningData,
              builder: (context, snapshot) {
                if (snapshot.hasError) {
                  return const Text(
                      'Não foi possível carregar os dados de planejamento.');
                }
                final inputs = snapshot.data;
                if (inputs == null) {
                  return const Center(child: CircularProgressIndicator());
                }
                if (inputs.month != data.month) {
                  return const Text(
                      'As competências da base de planejamento e dos indicadores divergem.');
                }
                final origin = data.city(state.territoryCode);
                final admissions = origin.admissions[data.month] ?? 0;
                final patientDays = origin.patientDays ?? 0;
                final hasOriginData = admissions > 0 && patientDays > 0;
                final targets = estimateDestinations(
                  origin: origin,
                  cities: data.cities,
                  referenceMonth: data.month,
                  distances: inputs.distancesFrom(origin.code),
                  flows: inputs.flowsFrom(origin.code),
                );
                return Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      PageHeading(
                        eyebrow: 'SIH/SUS · CNES · BASE LOCAL',
                        title: 'Planejamento operacional',
                        subtitle:
                            'Cenário mensal de redistribuição · ${data.month}',
                      ),
                      Panel(
                          child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                            const PanelHead('Município de origem'),
                            MunicipalityPicker(
                                data: data,
                                selected: origin.code,
                                onChanged: state.selectTerritory),
                            if (hasOriginData) ...[
                              const SizedBox(height: 12),
                              Text(
                                  'Internações a considerar: ${math.min(_requested, admissions)}'),
                              Slider(
                                min: 1,
                                max: math.max(2, admissions).toDouble(),
                                value:
                                    math.min(_requested, admissions).toDouble(),
                                divisions: math.max(1, admissions - 1),
                                onChanged: admissions == 1
                                    ? null
                                    : (value) => setState(
                                        () => _requested = value.round()),
                              ),
                              Text(
                                  'Permanência média na origem: ${(patientDays / admissions).toStringAsFixed(1)} dias'),
                            ],
                          ])),
                      const SizedBox(height: 16),
                      Panel(
                          child: Column(children: [
                        const PanelHead('Destinos com margem estimada',
                            subtitle:
                                'Ordenados pela distância em linha reta entre sedes'),
                        if (!hasOriginData)
                          const Text(
                              'A origem precisa ter internações e pacientes-dia registrados na competência.')
                        else if (targets.isEmpty)
                          const Text(
                              'Sem destinos com dados suficientes e margem positiva.')
                        else
                          for (final target in targets.take(10))
                            ListTile(
                              contentPadding: EdgeInsets.zero,
                              title: Text(target.name),
                              subtitle: Text(
                                '${target.distance.toStringAsFixed(1)} km · Fluxo observado: ${metricValue(target.flow)}',
                              ),
                              trailing: Text(
                                  '${metricValue(math.min(_requested, target.limit))} / ${metricValue(target.limit)}'),
                            ),
                        if (targets.isNotEmpty)
                          const Text(
                              'Internações no cenário / limite estimado por destino. Cada destino é uma alternativa independente.'),
                      ])),
                      const SizedBox(height: 16),
                      const Note(
                        strong: 'Cenário exploratório com dados históricos.',
                        text:
                            'A margem usa leitos SUS × dias do mês menos pacientes-dia observados. '
                            'O limite usa a permanência média da origem. O fluxo observado conta internações '
                            'por residência na origem e hospital no destino. O cenário exige avaliação da regulação, '
                            'do transporte e da disponibilidade assistencial.',
                      ),
                    ]);
              },
            ));
  }
}
