import 'package:flutter/material.dart';
import '../application/planning/allocation_service.dart';
import '../data.dart';
import '../state.dart';
import '../theme.dart';
import '../widgets/charts.dart';
import '../widgets/common.dart';

class MapPage extends StatefulWidget {
  const MapPage({super.key});
  @override
  State<MapPage> createState() => _MapPageState();
}

class _MapPageState extends State<MapPage> {
  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final city = s.city;
    const allocationService = AllocationService();
    final support = cities.where((c) => c.name != city.name).toList()
      ..sort((a, b) => allocationService.distanceKm(city, a).compareTo(allocationService.distanceKm(city, b)));
    final nearby = support.take(3).toList();
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      const PageHeading(eyebrow: 'ANÁLISE TERRITORIAL', title: 'Mapa de saúde', subtitle: 'Identifique pressões, vizinhanças e oportunidades de apoio regional.'),
      const Note(warning: true, strong: 'Cobertura demonstrativa.', text: 'O mapa contém seis municípios fictícios de demonstração. Os filtros epidemiológicos e a cobertura estadual dependem da ingestão e validação dos CSVs oficiais.'),
      SplitRow(
        leftFlex: 3, rightFlex: 2,
        left: Panel(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          const Text('Santa Catarina', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
          const Text('6 municípios demonstrativos • não representa cobertura estadual', style: TextStyle(color: C.muted, fontSize: 12)),
          const SizedBox(height: 16),
          HealthMap(large: true, selected: s.selectedCity, onSelect: s.setCity),
          const SizedBox(height: 16),
          Row(children: [
            const Text('Pressão assistencial', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 12)),
            const SizedBox(width: 12),
            const Text('Baixa', style: TextStyle(fontSize: 12, color: C.muted)),
            const SizedBox(width: 8),
            Expanded(child: Container(height: 8, decoration: BoxDecoration(borderRadius: BorderRadius.circular(4), gradient: const LinearGradient(colors: [C.sage, C.sand, C.amber, C.orange])))),
            const SizedBox(width: 8),
            const Text('Crítica', style: TextStyle(fontSize: 12, color: C.muted)),
          ]),
        ])),
        right: Panel(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            RiskPill(city.risk),
            const Spacer(),
            Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
              const Eyebrow('ÍNDICE DE PRESSÃO', color: C.muted),
              Text.rich(TextSpan(children: [
                TextSpan(text: '${city.pressure}', style: const TextStyle(fontSize: 34, fontWeight: FontWeight.w800)),
                const TextSpan(text: '/100', style: TextStyle(color: C.muted)),
              ])),
            ]),
          ]),
          Text(city.name, style: Theme.of(context).textTheme.headlineMedium),
          Text('${city.region} • cenário demonstrativo', style: const TextStyle(color: C.muted)),
          const SizedBox(height: 18),
          _bar('Demanda atual', city.demand, C.orange),
          _bar('Capacidade', city.capacity, C.green2),
          const SizedBox(height: 8),
          Row(children: [
            _stat('OCUPAÇÃO', '${city.occupancy}%', C.text),
            _stat('TENDÊNCIA', '${city.trend >= 0 ? '+' : ''}${city.trend}%', C.orange),
            _stat('MUNICÍPIOS PRÓXIMOS', '3', C.text),
          ]),
          const SizedBox(height: 18),
          const Text('Municípios próximos (apoio a validar)', style: TextStyle(fontWeight: FontWeight.w700)),
          const SizedBox(height: 6),
          for (final c in nearby)
            ListTile(
              contentPadding: EdgeInsets.zero, dense: true,
              title: Text(c.name, style: const TextStyle(fontWeight: FontWeight.w600)),
              subtitle: Text(c.region),
              trailing: Text('${allocationService.distanceKm(city, c).toStringAsFixed(0)} km', style: const TextStyle(color: C.muted)),
              onTap: () => s.setCity(c.name),
            ),
          const SizedBox(height: 12),
          PrimaryButton('Abrir diagnóstico municipal', full: true, onPressed: () => s.go(PageId.cities)),
        ])),
      ),
    ]);
  }

  Widget _bar(String l, int v, Color c) => Padding(
        padding: const EdgeInsets.only(bottom: 12),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [Text(l, style: const TextStyle(color: C.muted)), const Spacer(), Text('$v', style: const TextStyle(fontWeight: FontWeight.w700))]),
          const SizedBox(height: 6),
          Bar(v / 500, color: c),
        ]),
      );

  Widget _stat(String l, String v, Color c) => Expanded(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Eyebrow(l, color: C.muted),
          const SizedBox(height: 4),
          Text(v, style: TextStyle(fontSize: 20, fontWeight: FontWeight.w800, color: c)),
        ]),
      );
}
