import 'package:material_ui/material_ui.dart';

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
