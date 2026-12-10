import 'package:flutter/material.dart';
import 'data.dart';
import 'pages/cities_page.dart';
import 'pages/data_page.dart';
import 'pages/forecasts_page.dart';
import 'pages/map_page.dart';
import 'pages/overview_page.dart';
import 'pages/planning_page.dart';
import 'state.dart';
import 'theme.dart';
import 'widgets/agent_drawer.dart';
import 'widgets/common.dart';
import 'widgets/manager_profile_dialog.dart';

class AppShell extends StatefulWidget {
  const AppShell({super.key});
  @override
  State<AppShell> createState() => _AppShellState();
}

class _AppShellState extends State<AppShell> {
  final _scaffoldKey = GlobalKey<ScaffoldState>();

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    return LayoutBuilder(builder: (context, c) {
      final wide = c.maxWidth >= 1000;
      return Scaffold(
        key: _scaffoldKey,
        drawer: wide ? null : const Drawer(backgroundColor: C.green, child: _Sidebar()),
        endDrawer: state.canUseAssistant ? const AgentDrawer() : null,
        body: Row(children: [
          if (wide) const SizedBox(width: 260, child: ColoredBox(color: C.green, child: _Sidebar())),
          Expanded(
            child: Column(children: [
              _Header(
                wide: wide,
                onOpenMenu: () => _scaffoldKey.currentState?.openDrawer(),
                onOpenAgent: () => _scaffoldKey.currentState?.openEndDrawer(),
              ),
              if (state.loadingOverview || state.loadingSubView)
                const LinearProgressIndicator(minHeight: 2, color: C.orange, backgroundColor: C.line),
              Expanded(
                child: SingleChildScrollView(
                  key: PageStorageKey(state.page),
                  padding: EdgeInsets.all(wide ? 32 : 16),
                  child: Center(
                    child: ConstrainedBox(
                      constraints: const BoxConstraints(maxWidth: 1360),
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        if (state.errorMessage != null)
                          Note(strong: 'Atenção:', text: state.errorMessage!, critical: true),
                        if (state.statusMessage != null)
                          Note(strong: 'Atualização:', text: state.statusMessage!),
                        if (state.allowedPages.isEmpty)
                          const EmptyPanel(
                            title: 'Nenhum módulo liberado para esta conta',
                            message: 'Solicite ao Gestor Regional a liberação de módulos e Regiões de Saúde (CIR).',
                          )
                        else
                          _page(state.page),
                      ]),
                    ),
                  ),
                ),
              ),
            ]),
          ),
        ]),
      );
    });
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
    const white70 = TextStyle(color: Colors.white70, fontSize: 11, letterSpacing: 1.2);
    final user = s.currentUser;
    final alertCount = s.criticalAlertCount;
    final visibleNav = [
      for (final item in nav)
        if (s.allowedPages.contains(item.id)) item,
    ];

    return SafeArea(
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            Container(
              width: 36,
              height: 36,
              alignment: Alignment.center,
              decoration: BoxDecoration(color: C.orange, borderRadius: BorderRadius.circular(10)),
              child: const Text('S', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w800, fontSize: 18)),
            ),
            const SizedBox(width: 10),
            const Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text('SAURU', overflow: TextOverflow.ellipsis, style: TextStyle(color: Colors.white, fontWeight: FontWeight.w800, letterSpacing: 1.5)),
                Text('HEALTH INTELLIGENCE', overflow: TextOverflow.ellipsis, style: TextStyle(color: Colors.white54, fontSize: 9, letterSpacing: 1.2)),
              ]),
            ),
          ]),
          const SizedBox(height: 24),
          const Text('AMBIENTE', style: white70),
          const SizedBox(height: 8),
          Container(
            padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(color: Colors.white10, borderRadius: BorderRadius.circular(10)),
            child: Row(children: [
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 3),
                decoration: BoxDecoration(color: Colors.white24, borderRadius: BorderRadius.circular(6)),
                child: const Text('SC', style: TextStyle(color: Colors.white, fontSize: 11, fontWeight: FontWeight.w700)),
              ),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  s.overview?.region.name ?? 'Gestão Regional',
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w600),
                ),
              ),
              Text(
                fmtMonthLabel(s.referenceMonth),
                style: const TextStyle(color: Colors.white54, fontSize: 11),
              ),
            ]),
          ),
          const SizedBox(height: 20),
          for (final item in visibleNav)
            Padding(
              padding: const EdgeInsets.only(bottom: 4),
              child: Material(
                color: s.page == item.id ? Colors.white.withValues(alpha: .12) : Colors.transparent,
                borderRadius: BorderRadius.circular(10),
                child: InkWell(
                  borderRadius: BorderRadius.circular(10),
                  onTap: () {
                    s.go(item.id);
                    if (Scaffold.maybeOf(context)?.isDrawerOpen ?? false) Navigator.pop(context);
                  },
                  child: Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 11),
                    child: Row(children: [
                      Icon(item.icon, size: 19, color: s.page == item.id ? Colors.white : Colors.white60),
                      const SizedBox(width: 12),
                      Expanded(
                        child: Text(
                          item.label,
                          overflow: TextOverflow.ellipsis,
                          style: TextStyle(color: s.page == item.id ? Colors.white : Colors.white70, fontWeight: FontWeight.w500),
                        ),
                      ),
                      if (item.id == PageId.overview && alertCount > 0)
                        Container(
                          padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 2),
                          decoration: BoxDecoration(color: C.statusCritical, borderRadius: BorderRadius.circular(20)),
                          child: Text('$alertCount', style: const TextStyle(color: Colors.white, fontSize: 11, fontWeight: FontWeight.w700)),
                        ),
                    ]),
                  ),
                ),
              ),
            ),
          const Spacer(),
          Container(
            padding: const EdgeInsets.all(14),
            decoration: BoxDecoration(color: Colors.white10, borderRadius: BorderRadius.circular(12)),
            child: const Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Icon(Icons.verified_outlined, color: C.orange, size: 18),
              SizedBox(height: 6),
              Text('Dados SUS agregados', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700)),
              SizedBox(height: 4),
              Text('Fontes oficiais CNES, SIH/SUS e IBGE sem dados individuais de pacientes (RN-10).',
                  style: TextStyle(color: Colors.white60, fontSize: 11, height: 1.35)),
            ]),
          ),
          const SizedBox(height: 14),
          Material(
            color: Colors.white.withValues(alpha: .08),
            borderRadius: BorderRadius.circular(12),
            child: InkWell(
              key: const Key('sidebar_profile_button'),
              borderRadius: BorderRadius.circular(12),
              onTap: () {
                if (Scaffold.maybeOf(context)?.isDrawerOpen ?? false) Navigator.pop(context);
                showManagerProfileDialog(context);
              },
              child: Padding(
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 9),
                child: Row(children: [
                  CircleAvatar(
                    radius: 17,
                    backgroundColor: C.orange,
                    child: Text(
                      user?.initials ?? 'US',
                      style: const TextStyle(color: Colors.white, fontSize: 12, fontWeight: FontWeight.w700),
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(
                        user?.name ?? 'Usuário SAURU',
                        overflow: TextOverflow.ellipsis,
                        style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w600),
                      ),
                      Text(
                        user?.roleLabel ?? 'Usuário Comum',
                        overflow: TextOverflow.ellipsis,
                        style: const TextStyle(color: Colors.white70, fontSize: 12),
                      ),
                    ]),
                  ),
                  Icon(
                    s.canManageUsers ? Icons.manage_accounts_outlined : Icons.chevron_right,
                    color: Colors.white60,
                    size: 18,
                  ),
                ]),
              ),
            ),
          ),
        ]),
      ),
    );
  }
}

class _Header extends StatelessWidget {
  final bool wide;
  final VoidCallback onOpenMenu;
  final VoidCallback onOpenAgent;

  const _Header({
    required this.wide,
    required this.onOpenMenu,
    required this.onOpenAgent,
  });

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final title = nav.firstWhere((n) => n.id == s.page).label;
    final pageRegions = s.allowedRegionsForCurrentPage;
    final availableRegions = pageRegions.isNotEmpty ? pageRegions : s.regions;

    final regionOptions = [
      for (final r in availableRegions) SelectOption(r.regionId, '${r.regionId} · ${r.name}'),
      if (availableRegions.isEmpty) SelectOption(s.selectedRegionId, 'CIR ${s.selectedRegionId}'),
    ];
    final bedOptions = [
      for (final b in BedTypes.all) SelectOption(b, BedTypes.label(b)),
    ];

    return Container(
      width: double.infinity,
      padding: EdgeInsets.symmetric(horizontal: wide ? 24 : 12, vertical: wide ? 10 : 8),
      decoration: const BoxDecoration(color: C.bg, border: Border(bottom: BorderSide(color: C.line))),
      child: SafeArea(
        bottom: false,
        child: wide
            ? Row(children: [
                Row(mainAxisSize: MainAxisSize.min, children: [
                  const Text('SAURU', style: TextStyle(color: C.muted, fontSize: 13)),
                  const Icon(Icons.chevron_right, size: 16, color: C.muted),
                  Text(title, style: const TextStyle(fontWeight: FontWeight.w700)),
                ]),
                const SizedBox(width: 16),
                Expanded(
                  child: Wrap(
                    spacing: 8,
                    runSpacing: 8,
                    alignment: WrapAlignment.end,
                    crossAxisAlignment: WrapCrossAlignment.center,
                    children: [
                      SelectDropdown(
                        dropdownKey: const Key('region_selector'),
                        value: s.selectedRegionId,
                        options: regionOptions,
                        onChanged: s.selectRegion,
                        compact: true,
                      ),
                      SelectDropdown(
                        dropdownKey: const Key('bed_type_selector'),
                        value: s.bedType,
                        options: bedOptions,
                        onChanged: s.setBedType,
                        compact: true,
                      ),
                      if (s.canUseAssistant)
                        FilledButton.icon(
                          key: const Key('open_agent_drawer_button'),
                          onPressed: onOpenAgent,
                          icon: const Icon(Icons.auto_awesome, size: 16),
                          label: const Text('Assistente IA'),
                          style: FilledButton.styleFrom(
                            backgroundColor: C.green,
                            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 11),
                            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
                          ),
                        ),
                      if (s.canResetDemo)
                        OutlinedButton.icon(
                          key: const Key('reset_demo_button'),
                          onPressed: s.resetting ? null : () => s.resetDemo(),
                          icon: const Icon(Icons.restart_alt, size: 16),
                          label: const Text('Resetar demo'),
                          style: OutlinedButton.styleFrom(
                            foregroundColor: C.green,
                            backgroundColor: Colors.white,
                            side: const BorderSide(color: C.line),
                            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 11),
                          ),
                        ),
                      _HeaderProfileAvatar(
                        initials: s.currentUser?.initials ?? 'US',
                        tooltip: s.canManageUsers ? 'Perfil, usuários e permissões' : 'Minha conta e acessos',
                        onTap: () => showManagerProfileDialog(context),
                      ),
                      OutlinedButton.icon(
                        key: const Key('logout_button'),
                        onPressed: () => s.logout(),
                        icon: const Icon(Icons.logout_rounded, size: 16),
                        label: const Text('Sair'),
                        style: OutlinedButton.styleFrom(
                          foregroundColor: C.muted,
                          backgroundColor: Colors.white,
                          side: const BorderSide(color: C.line),
                          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 11),
                        ),
                      ),
                    ],
                  ),
                ),
              ])
            : Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                Row(children: [
                  IconButton(
                    icon: const Icon(Icons.menu),
                    onPressed: onOpenMenu,
                    tooltip: 'Abrir menu',
                    visualDensity: VisualDensity.compact,
                  ),
                  const SizedBox(width: 2),
                  Expanded(
                    child: Text(
                      title,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15),
                    ),
                  ),
                  if (s.canUseAssistant)
                    FilledButton.icon(
                      key: const Key('open_agent_drawer_button'),
                      onPressed: onOpenAgent,
                      icon: const Icon(Icons.auto_awesome, size: 15),
                      label: const Text('IA'),
                      style: FilledButton.styleFrom(
                        backgroundColor: C.green,
                        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
                        minimumSize: const Size(0, 34),
                        tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
                      ),
                    ),
                  if (s.canResetDemo)
                    IconButton(
                      key: const Key('reset_demo_button'),
                      onPressed: s.resetting ? null : () => s.resetDemo(),
                      icon: const Icon(Icons.restart_alt, size: 20, color: C.green),
                      tooltip: 'Resetar demo',
                      visualDensity: VisualDensity.compact,
                    ),
                  Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 2),
                    child: _HeaderProfileAvatar(
                      initials: s.currentUser?.initials ?? 'US',
                      tooltip: s.canManageUsers ? 'Perfil, usuários e permissões' : 'Minha conta e acessos',
                      onTap: () => showManagerProfileDialog(context),
                    ),
                  ),
                  IconButton(
                    key: const Key('logout_button'),
                    onPressed: () => s.logout(),
                    icon: const Icon(Icons.logout_rounded, size: 19, color: C.muted),
                    tooltip: 'Sair',
                    visualDensity: VisualDensity.compact,
                  ),
                ]),
                const SizedBox(height: 6),
                Row(children: [
                  Expanded(
                    flex: 3,
                    child: SelectDropdown(
                      dropdownKey: const Key('region_selector'),
                      value: s.selectedRegionId,
                      options: regionOptions,
                      onChanged: s.selectRegion,
                      compact: true,
                      expand: true,
                    ),
                  ),
                  const SizedBox(width: 8),
                  Expanded(
                    flex: 2,
                    child: SelectDropdown(
                      dropdownKey: const Key('bed_type_selector'),
                      value: s.bedType,
                      options: bedOptions,
                      onChanged: s.setBedType,
                      compact: true,
                      expand: true,
                    ),
                  ),
                ]),
              ]),
      ),
    );
  }
}

class _HeaderProfileAvatar extends StatelessWidget {
  final String initials;
  final String tooltip;
  final VoidCallback onTap;

  const _HeaderProfileAvatar({
    required this.initials,
    required this.tooltip,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return Tooltip(
      message: tooltip,
      child: Material(
        color: C.orange,
        shape: const CircleBorder(),
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          key: const Key('header_profile_button'),
          onTap: onTap,
          child: SizedBox(
            width: 34,
            height: 34,
            child: Center(
              child: Text(
                initials,
                style: const TextStyle(color: Colors.white, fontSize: 12, fontWeight: FontWeight.w700),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
