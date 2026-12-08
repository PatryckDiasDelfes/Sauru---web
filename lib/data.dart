import 'package:flutter/material.dart';
import 'theme.dart';

enum PageId { overview, map, forecasts, cities, planning, data }

class NavItem {
  final PageId id;
  final String label;
  final IconData icon;
  const NavItem(this.id, this.label, this.icon);
}

const nav = [
  NavItem(PageId.overview, 'Visão geral', Icons.grid_view_rounded),
  NavItem(PageId.map, 'Mapa de saúde', Icons.map_outlined),
  NavItem(PageId.forecasts, 'Previsões', Icons.trending_up_rounded),
  NavItem(PageId.cities, 'Municípios', Icons.apartment_outlined),
  NavItem(PageId.planning, 'Planejamento', Icons.route_outlined),
  NavItem(PageId.data, 'Dados e indicadores', Icons.storage_outlined),
];

class City {
  final String name, region, risk;
  final int pressure, demand, capacity, trend, beds, occupancy, professionals, equipment;
  final Color color;
  const City(this.name, this.region, this.pressure, this.demand, this.capacity, this.trend, this.risk, this.color,
      this.beds, this.occupancy, this.professionals, this.equipment);
}

const cities = [
  City('Lages', 'Serra', 91, 284, 210, 18, 'Crítico', C.orange, 210, 94, 1260, 87),
  City('Chapecó', 'Oeste', 78, 312, 276, 11, 'Alto', C.amber, 276, 86, 1498, 112),
  City('Joinville', 'Norte', 72, 510, 468, 8, 'Alto', C.amber, 468, 83, 2841, 194),
  City('Blumenau', 'Vale', 64, 340, 329, 4, 'Atenção', C.sand, 329, 78, 1832, 136),
  City('Florianópolis', 'Grande Florianópolis', 48, 386, 438, -3, 'Estável', C.sage, 438, 71, 3204, 228),
  City('Criciúma', 'Sul', 57, 236, 248, 2, 'Atenção', C.sage2, 248, 76, 1344, 105),
];

City cityByName(String n) => cities.firstWhere((c) => c.name == n);

const diseases = ['Síndromes respiratórias', 'Dengue', 'Trauma'];
const periods = ['Últimos 90 dias', 'Últimos 30 dias', 'Últimos 12 meses'];
const horizons = ['8 semanas', '12 semanas', '24 semanas'];

Color riskColor(String r) => switch (r) {
      'Crítico' => C.orange,
      'Alto' => C.amber,
      'Atenção' => const Color(0xFFB8962E),
      _ => C.sage,
    };

String fmtInt(int v) {
  final s = v.toString();
  final b = StringBuffer();
  for (var i = 0; i < s.length; i++) {
    if (i > 0 && (s.length - i) % 3 == 0) b.write('.');
    b.write(s[i]);
  }
  return b.toString();
}
