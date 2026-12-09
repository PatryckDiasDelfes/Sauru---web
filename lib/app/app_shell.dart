import 'package:material_ui/material_ui.dart';

import '../presentation/pages/cities_page.dart';
import '../presentation/pages/data_page.dart';
import '../presentation/pages/forecasts_page.dart';
import '../presentation/pages/map_page.dart';
import '../presentation/pages/overview_page.dart';
import '../presentation/pages/planning_page.dart';
import '../presentation/theme.dart';
import 'navigation.dart';
import 'state.dart';

class AppShell extends StatefulWidget {
  const AppShell({super.key});
  @override
  State<AppShell> createState() => _AppShellState();
}

class _AppShellState extends State<AppShell> {
  final state = AppState();

  @override
  void dispose() {
    state.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return AppScope(
      state: state,
      child: LayoutBuilder(
        builder: (context, c) {
          final wide = c.maxWidth >= 1000;
          return ListenableBuilder(
            listenable: state,
            builder: (context, _) => Scaffold(
              drawer: wide
                  ? null
                  : const Drawer(backgroundColor: C.green, child: _Sidebar()),
              body: Row(
                children: [
                  if (wide)
                    const SizedBox(
                      width: 260,
                      child: ColoredBox(color: C.green, child: _Sidebar()),
                    ),
                  Expanded(
                    child: Column(
                      children: [
                        _Header(wide: wide),
                        Expanded(
                          child: SingleChildScrollView(
                            key: PageStorageKey(state.page),
                            padding: EdgeInsets.all(wide ? 32 : 16),
                            child: Center(
                              child: ConstrainedBox(
                                constraints: const BoxConstraints(
                                  maxWidth: 1360,
                                ),
                                child: _page(state.page),
                              ),
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          );
        },
      ),
    );
  }

  Widget _page(PageId p) => switch (p) {
    PageId.overview => const OverviewPage(),
    PageId.map => const MapPage(),
    PageId.forecasts => const ForecastsPage(),
    PageId.cities => const CitiesPage(),
    PageId.planning => const PlanningPage(),
    PageId.data => const DataPage(),
  };
}

class _Sidebar extends StatelessWidget {
  const _Sidebar();
  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    const white70 = TextStyle(
      color: Colors.white70,
      fontSize: 11,
      letterSpacing: 1.2,
    );
    return SafeArea(
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Container(
                  width: 36,
                  height: 36,
                  alignment: Alignment.center,
                  decoration: BoxDecoration(
                    color: C.orange,
                    borderRadius: BorderRadius.circular(10),
                  ),
                  child: const Text(
                    'S',
                    style: TextStyle(
                      color: Colors.white,
                      fontWeight: FontWeight.w800,
                      fontSize: 18,
                    ),
                  ),
                ),
                const SizedBox(width: 10),
                const Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'SAURU',
                      style: TextStyle(
                        color: Colors.white,
                        fontWeight: FontWeight.w800,
                        letterSpacing: 1.5,
                      ),
                    ),
                    Text(
                      'HEALTH INTELLIGENCE',
                      style: TextStyle(
                        color: Colors.white54,
                        fontSize: 9,
                        letterSpacing: 1.2,
                      ),
                    ),
                  ],
                ),
              ],
            ),
            const SizedBox(height: 28),
            const Text('AMBIENTE', style: white70),
            const SizedBox(height: 8),
            Container(
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(
                color: Colors.white10,
                borderRadius: BorderRadius.circular(10),
              ),
              child: Row(
                children: [
                  Container(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 6,
                      vertical: 3,
                    ),
                    decoration: BoxDecoration(
                      color: Colors.white24,
                      borderRadius: BorderRadius.circular(6),
                    ),
                    child: const Text(
                      'SC',
                      style: TextStyle(
                        color: Colors.white,
                        fontSize: 11,
                        fontWeight: FontWeight.w700,
                      ),
                    ),
                  ),
                  const SizedBox(width: 8),
                  const Expanded(
                    child: Text(
                      'Gestão Estadual',
                      style: TextStyle(
                        color: Colors.white,
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                  ),
                  const Icon(
                    Icons.chevron_right,
                    color: Colors.white54,
                    size: 18,
                  ),
                ],
              ),
            ),
            const SizedBox(height: 24),
            for (final item in nav)
              Padding(
                padding: const EdgeInsets.only(bottom: 4),
                child: Material(
                  color: s.page == item.id
                      ? Colors.white.withValues(alpha: .12)
                      : Colors.transparent,
                  borderRadius: BorderRadius.circular(10),
                  child: InkWell(
                    borderRadius: BorderRadius.circular(10),
                    onTap: () {
                      s.go(item.id);
                      if (Scaffold.maybeOf(context)?.isDrawerOpen ?? false) {
                        Navigator.pop(context);
                      }
                    },
                    child: Padding(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 12,
                        vertical: 11,
                      ),
                      child: Row(
                        children: [
                          Icon(
                            item.icon,
                            size: 19,
                            color: s.page == item.id
                                ? Colors.white
                                : Colors.white60,
                          ),
                          const SizedBox(width: 12),
                          Expanded(
                            child: Text(
                              item.label,
                              style: TextStyle(
                                color: s.page == item.id
                                    ? Colors.white
                                    : Colors.white70,
                                fontWeight: FontWeight.w500,
                              ),
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
              ),
            const Spacer(),
            Container(
              padding: const EdgeInsets.all(14),
              decoration: BoxDecoration(
                color: Colors.white10,
                borderRadius: BorderRadius.circular(12),
              ),
              child: const Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Icon(Icons.info_outline, color: C.orange, size: 18),
                  SizedBox(height: 6),
                  Text(
                    'Base local do SUS',
                    style: TextStyle(
                      color: Colors.white,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                  SizedBox(height: 4),
                  Text(
                    'Indicadores e cenários com dados históricos.',
                    style: TextStyle(color: Colors.white60, fontSize: 12),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 14),
            const Row(
              children: [
                CircleAvatar(
                  radius: 17,
                  backgroundColor: C.orange,
                  child: Text(
                    'AM',
                    style: TextStyle(
                      color: Colors.white,
                      fontSize: 12,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                ),
                SizedBox(width: 10),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Alex Martins',
                        style: TextStyle(
                          color: Colors.white,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                      Text(
                        'Gestão estadual',
                        style: TextStyle(color: Colors.white54, fontSize: 12),
                      ),
                    ],
                  ),
                ),
                Icon(Icons.chevron_right, color: Colors.white54, size: 18),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

class _Header extends StatelessWidget {
  final bool wide;
  const _Header({required this.wide});
  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final title = nav.firstWhere((n) => n.id == s.page).label;
    return Container(
      height: 64,
      padding: EdgeInsets.symmetric(horizontal: wide ? 32 : 8),
      decoration: const BoxDecoration(
        color: C.bg,
        border: Border(bottom: BorderSide(color: C.line)),
      ),
      child: SafeArea(
        bottom: false,
        child: Row(
          children: [
            if (!wide)
              Builder(
                builder: (ctx) => IconButton(
                  icon: const Icon(Icons.menu),
                  onPressed: () => Scaffold.of(ctx).openDrawer(),
                ),
              ),
            const Text('SAURU', style: TextStyle(color: C.muted)),
            const Icon(Icons.chevron_right, size: 16, color: C.muted),
            Flexible(
              child: Text(
                title,
                overflow: TextOverflow.ellipsis,
                style: const TextStyle(fontWeight: FontWeight.w700),
              ),
            ),
            const Spacer(),
            if (wide)
              OutlinedButton.icon(
                onPressed: () {},
                icon: const Icon(Icons.search, size: 18),
                label: const Text('Buscar município   ⌘ K'),
                style: OutlinedButton.styleFrom(
                  foregroundColor: C.muted,
                  side: const BorderSide(color: C.line),
                ),
              ),
            IconButton(
              onPressed: () {},
              icon: const Badge(
                smallSize: 8,
                backgroundColor: C.orange,
                child: Icon(Icons.notifications_none),
              ),
            ),
            const CircleAvatar(
              radius: 16,
              backgroundColor: C.green,
              child: Text(
                'AM',
                style: TextStyle(color: Colors.white, fontSize: 11),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
