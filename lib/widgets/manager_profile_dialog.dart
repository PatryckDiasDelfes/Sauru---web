import 'package:flutter/material.dart';
import '../data.dart';
import '../services/api_client.dart';
import '../state.dart';
import '../theme.dart';
import 'common.dart';

Future<void> showManagerProfileDialog(BuildContext context) {
  return showDialog<void>(
    context: context,
    builder: (_) => const ManagerProfileDialog(),
  );
}

enum _PermissionsMode { individual, copy, bulk }

class ManagerProfileDialog extends StatefulWidget {
  const ManagerProfileDialog({super.key});

  @override
  State<ManagerProfileDialog> createState() => _ManagerProfileDialogState();
}

class _ManagerProfileDialogState extends State<ManagerProfileDialog> with TickerProviderStateMixin {
  TabController? _tabController;
  bool _initialized = false;

  bool _loadingAdmin = false;
  bool _saving = false;
  String? _error;
  String? _feedback;

  List<UserSummary> _users = const [];
  PermissionsCatalog? _catalog;

  // Users tab state
  String _searchQuery = '';
  bool _editingUserForm = false;
  UserDetail? _editingUserDetail;
  final _nameCtrl = TextEditingController();
  final _loginCtrl = TextEditingController();
  final _emailCtrl = TextEditingController();
  final _passwordCtrl = TextEditingController();
  String _formRole = UserRoles.standardUser;
  String _formDefaultRegion = '42008';

  // Permissions tab state
  _PermissionsMode _permMode = _PermissionsMode.individual;
  int? _selectedPermUserId;
  bool _loadingUserPerms = false;
  final Map<int, Set<String>> _moduleRegions = {};
  final Set<int> _selectedFunctions = {};
  final Set<int> _expandedModules = {};

  // Copy permissions state
  int? _copySourceUserId;
  final Set<int> _copyTargetUserIds = {};
  bool _copyMerge = false;

  // Bulk permissions state
  bool _bulkGrant = true;
  final Set<int> _bulkUserIds = {};
  final Set<int> _bulkModuleIds = {};
  final Set<String> _bulkRegionCodes = {'42008'};
  final Set<int> _bulkFunctionIds = {};

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (_initialized) return;
    _initialized = true;
    final s = AppScope.of(context);
    final tabCount = 1 + (s.canManageUsers ? 1 : 0) + (s.canManagePermissions ? 1 : 0);
    _tabController = TabController(length: tabCount, vsync: this);
    if (s.canManageUsers) {
      _loadAdminData();
    }
  }

  @override
  void dispose() {
    _tabController?.dispose();
    _nameCtrl.dispose();
    _loginCtrl.dispose();
    _emailCtrl.dispose();
    _passwordCtrl.dispose();
    super.dispose();
  }

  List<UserSummary> _editableUsers(AppState s) {
    final selfId = s.currentUser?.id;
    return [for (final u in _users) if (u.id != selfId) u];
  }

  Future<void> _loadAdminData({bool preserveSelection = false}) async {
    final s = AppScope.of(context);
    setState(() {
      _loadingAdmin = true;
      _error = null;
    });
    try {
      final results = await Future.wait([
        s.api.listUsers(),
        s.api.getPermissionsCatalog(),
      ]);
      if (!mounted) return;
      final users = results[0] as List<UserSummary>;
      final catalog = results[1] as PermissionsCatalog;
      setState(() {
        _users = users;
        _catalog = catalog;
        if (catalog.regions.isNotEmpty && !catalog.regions.any((r) => r.code == _formDefaultRegion)) {
          _formDefaultRegion = catalog.regions.first.code;
        }
        final validRegionCodes = {for (final r in catalog.regions) r.code};
        _bulkRegionCodes.removeWhere((code) => !validRegionCodes.contains(code));
        if (_bulkRegionCodes.isEmpty && catalog.regions.isNotEmpty) {
          _bulkRegionCodes.add(validRegionCodes.contains('42008') ? '42008' : catalog.regions.first.code);
        }
        final targets = _editableUsers(s);
        if (!preserveSelection || _selectedPermUserId == null || !targets.any((u) => u.id == _selectedPermUserId)) {
          _selectedPermUserId = targets.isNotEmpty ? targets.first.id : null;
        }
        _copySourceUserId ??= users.isNotEmpty ? users.first.id : null;
        _loadingAdmin = false;
      });
      if (_selectedPermUserId != null && s.canManagePermissions) {
        await _loadUserPermissions(_selectedPermUserId!);
      }
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e.message;
        _loadingAdmin = false;
      });
    } catch (_) {
      if (!mounted) return;
      setState(() {
        _error = 'Não foi possível carregar os dados de usuários e permissões.';
        _loadingAdmin = false;
      });
    }
  }

  Future<void> _loadUserPermissions(int userId) async {
    final s = AppScope.of(context);
    setState(() {
      _loadingUserPerms = true;
      _error = null;
    });
    try {
      final perms = await s.api.getUserPermissions(userId);
      if (!mounted) return;
      setState(() {
        _moduleRegions.clear();
        for (final grant in perms.modules) {
          _moduleRegions.putIfAbsent(grant.moduleId, () => <String>{}).add(grant.healthRegionId);
        }
        _selectedFunctions
          ..clear()
          ..addAll(perms.functions);
        _loadingUserPerms = false;
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e.message;
        _loadingUserPerms = false;
      });
    } catch (_) {
      if (!mounted) return;
      setState(() {
        _error = 'Não foi possível carregar as permissões do usuário selecionado.';
        _loadingUserPerms = false;
      });
    }
  }

  void _openCreateUserForm() {
    final defaultCode = _catalog?.regions.any((r) => r.code == '42008') == true
        ? '42008'
        : (_catalog?.regions.isNotEmpty == true ? _catalog!.regions.first.code : '42008');
    setState(() {
      _editingUserForm = true;
      _editingUserDetail = null;
      _nameCtrl.clear();
      _loginCtrl.clear();
      _emailCtrl.clear();
      _passwordCtrl.clear();
      _formRole = UserRoles.standardUser;
      _formDefaultRegion = defaultCode;
      _error = null;
      _feedback = null;
    });
  }

  Future<void> _openEditUserForm(UserSummary summary) async {
    final s = AppScope.of(context);
    setState(() {
      _saving = true;
      _error = null;
      _feedback = null;
    });
    try {
      final detail = await s.api.getUserDetail(summary.id);
      if (!mounted) return;
      setState(() {
        _editingUserDetail = detail;
        _editingUserForm = true;
        _nameCtrl.text = detail.name;
        _loginCtrl.text = detail.login;
        _emailCtrl.text = detail.email;
        _passwordCtrl.clear();
        _formRole = detail.role;
        _formDefaultRegion = detail.defaultRegionCode;
        _saving = false;
      });
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() {
        _error = e.message;
        _saving = false;
      });
    } catch (_) {
      if (!mounted) return;
      setState(() {
        _error = 'Não foi possível carregar o cadastro do usuário.';
        _saving = false;
      });
    }
  }

  Future<void> _submitUserForm() async {
    final s = AppScope.of(context);
    final name = _nameCtrl.text.trim();
    final login = _loginCtrl.text.trim();
    final email = _emailCtrl.text.trim();
    final password = _passwordCtrl.text;

    if (name.isEmpty || login.isEmpty || email.isEmpty) {
      setState(() => _error = 'Preencha nome, login e e-mail do usuário.');
      return;
    }
    if (_editingUserDetail == null && password.length < 6) {
      setState(() => _error = 'A senha inicial deve ter pelo menos 6 caracteres.');
      return;
    }

    setState(() {
      _saving = true;
      _error = null;
      _feedback = null;
    });

    try {
      if (_editingUserDetail == null) {
        final managedRegions = _catalog?.managedRegionCodes ?? [_formDefaultRegion];
        final isManager = _formRole == UserRoles.regionalManager;
        final initialModules = isManager
            ? [
                for (final r in managedRegions)
                  for (final m in AppModules.allIds) ModulePermissionInput(healthRegionId: r, moduleId: m),
              ]
            : [ModulePermissionInput(healthRegionId: _formDefaultRegion, moduleId: AppModules.overview)];
        final initialFunctions = isManager ? AppFunctions.allIds : const <int>[];

        await s.api.createUser(
          name: name,
          login: login,
          email: email,
          role: _formRole,
          password: password,
          defaultRegionCode: _formDefaultRegion,
          modules: initialModules,
          functions: initialFunctions,
        );
        if (!mounted) return;
        setState(() {
          _editingUserForm = false;
          _feedback = 'Usuário "$name" criado com sucesso.';
        });
      } else {
        await s.api.updateUser(
          _editingUserDetail!.id,
          name: name,
          login: login,
          email: email,
          role: _formRole,
          defaultRegionCode: _formDefaultRegion,
          password: password.isNotEmpty ? password : null,
        );
        if (!mounted) return;
        setState(() {
          _editingUserForm = false;
          _editingUserDetail = null;
          _feedback = 'Cadastro de "$name" atualizado com sucesso.';
        });
      }
      await _loadAdminData(preserveSelection: true);
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() => _error = e.message);
    } catch (_) {
      if (!mounted) return;
      setState(() => _error = 'Não foi possível salvar os dados do usuário.');
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  Future<void> _toggleUserStatus(UserSummary user) async {
    final s = AppScope.of(context);
    setState(() {
      _saving = true;
      _error = null;
      _feedback = null;
    });
    try {
      final nextActive = !user.active;
      await s.api.updateUserStatus(user.id, nextActive);
      if (!mounted) return;
      setState(() {
        _feedback = nextActive
            ? 'Usuário "${user.name}" reativado com sucesso.'
            : 'Usuário "${user.name}" inativado e sessão revogada imediatamente.';
      });
      await _loadAdminData(preserveSelection: true);
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() => _error = e.message);
    } catch (_) {
      if (!mounted) return;
      setState(() => _error = 'Não foi possível atualizar a situação do usuário.');
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  Future<void> _saveUserPermissions() async {
    final targetId = _selectedPermUserId;
    if (targetId == null) return;
    final s = AppScope.of(context);

    final modules = <ModulePermissionInput>[];
    for (final entry in _moduleRegions.entries) {
      for (final code in entry.value) {
        modules.add(ModulePermissionInput(healthRegionId: code, moduleId: entry.key));
      }
    }
    final functions = _selectedFunctions.toList()..sort();

    setState(() {
      _saving = true;
      _error = null;
      _feedback = null;
    });
    try {
      await s.api.saveUserPermissions(
        targetId,
        UserPermissions(modules: modules, functions: functions),
      );
      if (!mounted) return;
      setState(() => _feedback = 'Permissões atualizadas e registradas na auditoria.');
      await _loadAdminData(preserveSelection: true);
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() => _error = e.message);
    } catch (_) {
      if (!mounted) return;
      setState(() => _error = 'Não foi possível salvar as permissões do usuário.');
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  Future<void> _submitCopyPermissions() async {
    final sourceId = _copySourceUserId;
    if (sourceId == null || _copyTargetUserIds.isEmpty) {
      setState(() => _error = 'Escolha o usuário de origem e ao menos um usuário de destino.');
      return;
    }
    final s = AppScope.of(context);
    setState(() {
      _saving = true;
      _error = null;
      _feedback = null;
    });
    try {
      await s.api.copyPermissions(
        sourceUserId: sourceId,
        targetUserIds: _copyTargetUserIds.toList(),
        merge: _copyMerge,
      );
      if (!mounted) return;
      setState(() {
        _feedback = _copyMerge
            ? 'Permissões somadas para ${_copyTargetUserIds.length} usuário(s).'
            : 'Permissões igualadas para ${_copyTargetUserIds.length} usuário(s).';
        _copyTargetUserIds.clear();
        _permMode = _PermissionsMode.individual;
      });
      await _loadAdminData(preserveSelection: true);
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() => _error = e.message);
    } catch (_) {
      if (!mounted) return;
      setState(() => _error = 'Não foi possível copiar as permissões.');
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  Future<void> _submitBulkPermissions() async {
    if (_bulkUserIds.isEmpty) {
      setState(() => _error = 'Selecione ao menos um usuário para a ação em massa.');
      return;
    }
    if (_bulkFunctionIds.isEmpty && (_bulkModuleIds.isEmpty || _bulkRegionCodes.isEmpty)) {
      setState(() => _error = 'Escolha módulos com Regiões de Saúde (CIR) ou funções operacionais.');
      return;
    }
    final s = AppScope.of(context);
    setState(() {
      _saving = true;
      _error = null;
      _feedback = null;
    });
    try {
      await s.api.applyBulkPermissions(
        userIds: _bulkUserIds.toList(),
        moduleIds: _bulkModuleIds.toList(),
        healthRegionCodes: _bulkRegionCodes.toList(),
        functionIds: _bulkFunctionIds.toList(),
        grant: _bulkGrant,
      );
      if (!mounted) return;
      setState(() {
        _feedback = _bulkGrant
            ? 'Acessos liberados em massa para ${_bulkUserIds.length} usuário(s).'
            : 'Acessos retirados em massa para ${_bulkUserIds.length} usuário(s).';
        _bulkUserIds.clear();
        _permMode = _PermissionsMode.individual;
      });
      await _loadAdminData(preserveSelection: true);
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() => _error = e.message);
    } catch (_) {
      if (!mounted) return;
      setState(() => _error = 'Não foi possível aplicar as permissões em massa.');
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = AppScope.of(context);
    final user = s.currentUser;
    final controller = _tabController;
    if (user == null || controller == null) return const SizedBox.shrink();

    final tabs = <Tab>[
      const Tab(key: Key('profile_tab_account'), text: 'Minha conta'),
      if (s.canManageUsers) const Tab(key: Key('profile_tab_users'), text: 'Usuários'),
      if (s.canManagePermissions) const Tab(key: Key('profile_tab_permissions'), text: 'Permissões'),
    ];

    final views = <Widget>[
      _buildAccountTab(user),
      if (s.canManageUsers) _buildUsersTab(s),
      if (s.canManagePermissions) _buildPermissionsTab(s),
    ];

    final compact = MediaQuery.sizeOf(context).width < 600;
    return Dialog(
      backgroundColor: C.bg,
      insetPadding: EdgeInsets.all(compact ? 10 : 24),
      clipBehavior: Clip.antiAlias,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18)),
      child: ConstrainedBox(
        constraints: const BoxConstraints(maxWidth: 1080, maxHeight: 780),
        child: Column(children: [
          Container(
            color: C.green,
            padding: EdgeInsets.fromLTRB(compact ? 16 : 24, compact ? 14 : 18, compact ? 10 : 16, compact ? 14 : 18),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              CircleAvatar(
                radius: compact ? 18 : 22,
                backgroundColor: C.orange,
                child: Text(
                  user.initials,
                  style: TextStyle(color: Colors.white, fontWeight: FontWeight.w800, fontSize: compact ? 13 : 15),
                ),
              ),
              SizedBox(width: compact ? 10 : 14),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Wrap(spacing: 8, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                    Text(
                      user.name,
                      style: TextStyle(color: Colors.white, fontSize: compact ? 15 : 18, fontWeight: FontWeight.w800),
                    ),
                    Container(
                      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 3),
                      decoration: BoxDecoration(color: Colors.white12, borderRadius: BorderRadius.circular(20)),
                      child: Text(
                        user.roleLabel,
                        style: const TextStyle(color: Colors.white, fontSize: 11, fontWeight: FontWeight.w700),
                      ),
                    ),
                  ]),
                  const SizedBox(height: 3),
                  Wrap(spacing: 6, runSpacing: 2, children: [
                    Text(user.login, style: const TextStyle(color: Colors.white70, fontSize: 12)),
                    Text(user.email, style: const TextStyle(color: Colors.white60, fontSize: 12)),
                  ]),
                ]),
              ),
              IconButton(
                key: const Key('profile_dialog_close'),
                onPressed: () => Navigator.of(context).pop(),
                icon: const Icon(Icons.close, color: Colors.white70),
                tooltip: 'Fechar',
                visualDensity: compact ? VisualDensity.compact : VisualDensity.standard,
              ),
            ]),
          ),
          Container(
            alignment: Alignment.centerLeft,
            decoration: const BoxDecoration(
              color: C.surface,
              border: Border(bottom: BorderSide(color: C.line)),
            ),
            child: TabBar(
              controller: controller,
              isScrollable: true,
              tabAlignment: TabAlignment.start,
              labelColor: C.green,
              unselectedLabelColor: C.muted,
              indicatorColor: C.orange,
              labelStyle: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
              tabs: tabs,
            ),
          ),
          if (_loadingAdmin || _saving || _loadingUserPerms)
            const LinearProgressIndicator(minHeight: 2, color: C.orange, backgroundColor: C.line),
          if (_error != null)
            Padding(
              padding: const EdgeInsets.fromLTRB(24, 14, 24, 0),
              child: Note(strong: 'Atenção:', text: _error!, critical: true),
            ),
          if (_feedback != null)
            Padding(
              padding: const EdgeInsets.fromLTRB(24, 14, 24, 0),
              child: Note(strong: 'Concluído:', text: _feedback!),
            ),
          Expanded(
            child: TabBarView(
              controller: controller,
              children: views,
            ),
          ),
        ]),
      ),
    );
  }

  Widget _buildAccountTab(ManagerProfile user) {
    final grouped = <int, List<String>>{};
    final moduleNames = <int, String>{};
    for (final p in user.permissions) {
      grouped.putIfAbsent(p.moduleId, () => <String>[]).add(p.healthRegionId);
      moduleNames[p.moduleId] = p.moduleName.isNotEmpty ? p.moduleName : AppModules.label(p.moduleId);
    }
    for (final list in grouped.values) {
      list.sort();
    }
    final sortedModuleIds = grouped.keys.toList()..sort();

    final compact = MediaQuery.sizeOf(context).width < 600;
    return SingleChildScrollView(
      padding: EdgeInsets.all(compact ? 14 : 24),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Panel(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            const PanelHead('Dados da conta', subtitle: 'Informações cadastrais e região inicial do usuário autenticado'),
            ResponsiveGrid(minItemWidth: 210, children: [
              _infoField('NOME', user.name),
              _infoField('LOGIN', user.login),
              _infoField('E-MAIL', user.email),
              _infoField('PERFIL', user.roleLabel),
              _infoField('REGIÃO PADRÃO (CIR)', user.defaultRegionCode ?? '42008'),
            ]),
          ]),
        ),
        const SizedBox(height: 16),
        SplitRow(
          breakpoint: 800,
          left: Panel(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              PanelHead(
                'Módulos e Regiões de Saúde (CIR)',
                subtitle: '${sortedModuleIds.length} módulo(s) liberado(s)',
              ),
              if (sortedModuleIds.isEmpty)
                const Text('Nenhum módulo liberado para esta conta.', style: TextStyle(color: C.muted))
              else
                for (final moduleId in sortedModuleIds)
                  Padding(
                    padding: const EdgeInsets.only(bottom: 12),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Wrap(
                        spacing: 8,
                        runSpacing: 6,
                        crossAxisAlignment: WrapCrossAlignment.center,
                        children: [
                          Row(mainAxisSize: MainAxisSize.min, children: [
                            const Icon(Icons.check_circle_outline, size: 16, color: C.statusNormal),
                            const SizedBox(width: 8),
                            Flexible(
                              child: Text(
                                moduleNames[moduleId] ?? AppModules.label(moduleId),
                                style: const TextStyle(fontWeight: FontWeight.w700),
                              ),
                            ),
                          ]),
                          Container(
                            padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
                            decoration: BoxDecoration(color: C.cream, borderRadius: BorderRadius.circular(14)),
                            child: Text(
                              grouped[moduleId]!.length >= 17
                                  ? 'Todas as ${grouped[moduleId]!.length} CIRs'
                                  : (grouped[moduleId]!.length == 1
                                      ? '1 CIR'
                                      : '${grouped[moduleId]!.length} CIRs'),
                              style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: C.green2),
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 6),
                      Wrap(
                        spacing: 6,
                        runSpacing: 6,
                        children: [
                          for (final code in grouped[moduleId]!.take(8))
                            Container(
                              padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                              decoration: BoxDecoration(
                                color: C.bg,
                                borderRadius: BorderRadius.circular(12),
                                border: Border.all(color: C.line),
                              ),
                              child: Text('CIR $code', style: const TextStyle(fontSize: 11, color: C.text)),
                            ),
                          if (grouped[moduleId]!.length > 8)
                            Container(
                              padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                              decoration: BoxDecoration(color: C.cream, borderRadius: BorderRadius.circular(12)),
                              child: Text(
                                '+${grouped[moduleId]!.length - 8} CIRs',
                                style: const TextStyle(fontSize: 11, color: C.muted, fontWeight: FontWeight.w600),
                              ),
                            ),
                        ],
                      ),
                    ]),
                  ),
            ]),
          ),
          right: Panel(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              PanelHead(
                'Funções operacionais liberadas',
                subtitle: '${user.functions.length} função(ões) ativa(s)',
              ),
              if (user.functions.isEmpty)
                const Text(
                  'Nenhuma função operacional avançada liberada. Solicite ao Gestor Regional se precisar simular ou aprovar transferências.',
                  style: TextStyle(color: C.muted, height: 1.45),
                )
              else
                for (final fnId in user.functions)
                  Padding(
                    padding: const EdgeInsets.only(bottom: 10),
                    child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      const Icon(Icons.verified_outlined, size: 17, color: C.orange),
                      const SizedBox(width: 8),
                      Expanded(
                        child: Text(
                          _functionLabel(fnId),
                          style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13),
                        ),
                      ),
                    ]),
                  ),
            ]),
          ),
        ),
      ]),
    );
  }

  String _functionLabel(int functionId) {
    final catalog = _catalog;
    if (catalog != null) {
      for (final fn in catalog.functions) {
        if (fn.id == functionId) return fn.description;
      }
    }
    return AppFunctions.label(functionId);
  }

  Widget _infoField(String label, String value) => Container(
        padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(
          color: C.bg,
          borderRadius: BorderRadius.circular(10),
          border: Border.all(color: C.line),
        ),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Eyebrow(label, color: C.muted),
          const SizedBox(height: 4),
          Text(value, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w700)),
        ]),
      );

  Widget _buildUsersTab(AppState s) {
    if (_editingUserForm) {
      return _buildUserForm(s);
    }

    final q = _searchQuery.trim().toLowerCase();
    final filtered = _users.where((u) {
      if (q.isEmpty) return true;
      return u.name.toLowerCase().contains(q) ||
          u.login.toLowerCase().contains(q) ||
          u.email.toLowerCase().contains(q) ||
          u.roleLabel.toLowerCase().contains(q);
    }).toList();

    final compact = MediaQuery.sizeOf(context).width < 600;
    return SingleChildScrollView(
      padding: EdgeInsets.all(compact ? 14 : 24),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Wrap(
          spacing: 12,
          runSpacing: 10,
          alignment: WrapAlignment.spaceBetween,
          crossAxisAlignment: WrapCrossAlignment.center,
          children: [
            SizedBox(
              width: compact ? double.infinity : 320,
              child: TextField(
                key: const Key('users_search_field'),
                onChanged: (v) => setState(() => _searchQuery = v),
                decoration: InputDecoration(
                  isDense: true,
                  filled: true,
                  fillColor: C.surface,
                  hintText: 'Buscar usuário...',
                  prefixIcon: const Icon(Icons.search, size: 18),
                  border: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: const BorderSide(color: C.line)),
                  enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: const BorderSide(color: C.line)),
                ),
              ),
            ),
            FilledButton.icon(
              key: const Key('new_user_button'),
              onPressed: _saving ? null : _openCreateUserForm,
              icon: const Icon(Icons.person_add_alt_1, size: 18),
              label: const Text('Novo usuário'),
              style: FilledButton.styleFrom(
                backgroundColor: C.green,
                padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
              ),
            ),
          ],
        ),
        const SizedBox(height: 16),
        if (_loadingAdmin && _users.isEmpty)
          const EmptyPanel(
            title: 'Carregando usuários...',
            message: 'Consultando contas vinculadas às Regiões de Saúde administradas.',
          )
        else if (filtered.isEmpty)
          const EmptyPanel(
            title: 'Nenhum usuário encontrado',
            message: 'Ajuste o filtro de busca ou cadastre um novo usuário.',
          )
        else
          Panel(
            padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 8),
            child: Column(children: [
              for (var i = 0; i < filtered.length; i++) _buildUserRow(s, filtered[i], isLast: i == filtered.length - 1),
            ]),
          ),
      ]),
    );
  }

  Widget _buildUserRow(AppState s, UserSummary user, {required bool isLast}) {
    final isSelf = user.id == s.currentUser?.id;
    return Container(
      padding: const EdgeInsets.symmetric(vertical: 14),
      decoration: BoxDecoration(
        border: isLast ? null : const Border(bottom: BorderSide(color: C.line)),
      ),
      child: Wrap(
        spacing: 12,
        runSpacing: 10,
        alignment: WrapAlignment.spaceBetween,
        crossAxisAlignment: WrapCrossAlignment.center,
        children: [
          ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 460),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Wrap(spacing: 8, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                Text(user.name, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                _badge(user.active ? 'Ativo' : 'Inativo', user.active ? C.statusNormal : C.statusCritical),
                _badge(user.roleLabel, C.green2),
                if (isSelf) _badge('Sua conta', C.orange),
              ]),
              const SizedBox(height: 3),
              Text(
                '${user.login} · ${user.email}',
                style: const TextStyle(color: C.muted, fontSize: 12),
              ),
              const SizedBox(height: 2),
              Text(
                'CIR padrão ${user.defaultRegionCode} · '
                '${user.moduleCount == 1 ? '1\u00A0módulo' : '${user.moduleCount}\u00A0módulos'} · '
                '${user.functionCount == 1 ? '1\u00A0função' : '${user.functionCount}\u00A0funções'}',
                style: const TextStyle(color: C.muted, fontSize: 11),
              ),
            ]),
          ),
          Wrap(spacing: 8, runSpacing: 8, children: [
            OutlinedButton.icon(
              key: Key('edit_user_${user.id}'),
              onPressed: _saving ? null : () => _openEditUserForm(user),
              icon: const Icon(Icons.edit_outlined, size: 16),
              label: const Text('Editar'),
              style: OutlinedButton.styleFrom(
                foregroundColor: C.green,
                side: const BorderSide(color: C.line),
              ),
            ),
            if (s.canManagePermissions && !isSelf)
              OutlinedButton.icon(
                onPressed: _saving
                    ? null
                    : () {
                        setState(() {
                          _selectedPermUserId = user.id;
                          _permMode = _PermissionsMode.individual;
                        });
                        _loadUserPermissions(user.id);
                        _tabController?.animateTo(_tabController!.length - 1);
                      },
                icon: const Icon(Icons.lock_open_outlined, size: 16),
                label: const Text('Permissões'),
                style: OutlinedButton.styleFrom(
                  foregroundColor: C.green2,
                  side: const BorderSide(color: C.line),
                ),
              ),
            Tooltip(
              message: isSelf
                  ? 'Você não pode inativar a própria conta'
                  : (user.active ? 'Inativar usuário e revogar sessão' : 'Reativar usuário'),
              child: OutlinedButton.icon(
                key: Key('toggle_user_status_${user.id}'),
                onPressed: (isSelf || _saving) ? null : () => _toggleUserStatus(user),
                icon: Icon(user.active ? Icons.person_off_outlined : Icons.check_circle_outline, size: 16),
                label: Text(user.active ? 'Inativar' : 'Ativar'),
                style: OutlinedButton.styleFrom(
                  foregroundColor: user.active ? C.statusCritical : C.statusNormal,
                  side: BorderSide(color: (user.active ? C.statusCritical : C.statusNormal).withValues(alpha: .45)),
                ),
              ),
            ),
          ]),
        ],
      ),
    );
  }

  Widget _buildUserForm(AppState s) {
    final isEdit = _editingUserDetail != null;
    final isSelf = isEdit && _editingUserDetail!.id == s.currentUser?.id;
    final regions = _catalog?.regions ?? const <HealthRegionOption>[];

    final compact = MediaQuery.sizeOf(context).width < 600;
    return SingleChildScrollView(
      padding: EdgeInsets.all(compact ? 14 : 24),
      child: Panel(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          PanelHead(
            isEdit ? 'Editar usuário' : 'Novo usuário',
            subtitle: isEdit
                ? 'Atualize os dados cadastrais. Alterações de e-mail, perfil ou senha revogam a sessão ativa.'
                : 'Usuários Comuns iniciam com acesso a Visão geral na CIR padrão; ajuste detalhes na aba Permissões.',
            trailing: TextButton.icon(
              onPressed: _saving ? null : () => setState(() => _editingUserForm = false),
              icon: const Icon(Icons.arrow_back, size: 16),
              label: const Text('Voltar para lista'),
            ),
          ),
          if (isSelf)
            const Note(
              warning: true,
              strong: 'Proteção de conta ativa.',
              text: 'Você não pode alterar seu próprio e-mail, perfil ou permissões por aqui. Peça a outro gestor.',
            ),
          ResponsiveGrid(minItemWidth: 280, children: [
            TextField(
              key: const Key('user_form_name'),
              controller: _nameCtrl,
              decoration: InputDecoration(
                labelText: 'Nome completo',
                border: OutlineInputBorder(borderRadius: BorderRadius.circular(10)),
              ),
            ),
            TextField(
              key: const Key('user_form_login'),
              controller: _loginCtrl,
              decoration: InputDecoration(
                labelText: 'Login (sem espaços)',
                border: OutlineInputBorder(borderRadius: BorderRadius.circular(10)),
              ),
            ),
            TextField(
              key: const Key('user_form_email'),
              controller: _emailCtrl,
              enabled: !isSelf,
              decoration: InputDecoration(
                labelText: 'E-mail institucional',
                border: OutlineInputBorder(borderRadius: BorderRadius.circular(10)),
              ),
            ),
            TextField(
              key: const Key('user_form_password'),
              controller: _passwordCtrl,
              obscureText: true,
              decoration: InputDecoration(
                labelText: isEdit ? 'Nova senha (opcional)' : 'Senha inicial (mín. 6 caracteres)',
                border: OutlineInputBorder(borderRadius: BorderRadius.circular(10)),
              ),
            ),
            SelectDropdown(
              dropdownKey: const Key('user_form_role'),
              label: 'Perfil de acesso',
              expand: true,
              value: _formRole,
              options: const [
                SelectOption(UserRoles.standardUser, 'Usuário Comum'),
                SelectOption(UserRoles.regionalManager, 'Gestor Regional'),
              ],
              onChanged: isSelf ? (_) {} : (v) => setState(() => _formRole = v),
            ),
            SelectDropdown(
              dropdownKey: const Key('user_form_default_region'),
              label: 'Região de Saúde padrão (CIR)',
              expand: true,
              value: _formDefaultRegion,
              options: [
                for (final r in regions) SelectOption(r.code, '${r.code} · ${r.name}'),
                if (regions.isEmpty) const SelectOption('42008', '42008 · Meio Oeste'),
              ],
              onChanged: (v) => setState(() => _formDefaultRegion = v),
            ),
          ]),
          const SizedBox(height: 20),
          Wrap(spacing: 10, runSpacing: 10, children: [
            FilledButton.icon(
              key: const Key('user_form_save_button'),
              onPressed: _saving ? null : _submitUserForm,
              icon: const Icon(Icons.save_outlined, size: 18),
              label: Text(isEdit ? 'Salvar alterações' : 'Criar usuário'),
              style: FilledButton.styleFrom(
                backgroundColor: C.green,
                padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 14),
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
              ),
            ),
            OutlinedButton(
              onPressed: _saving ? null : () => setState(() => _editingUserForm = false),
              style: OutlinedButton.styleFrom(
                foregroundColor: C.muted,
                side: const BorderSide(color: C.line),
                padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 14),
              ),
              child: const Text('Cancelar'),
            ),
          ]),
        ]),
      ),
    );
  }

  Widget _buildPermissionsTab(AppState s) {
    final catalog = _catalog;
    final editableUsers = _editableUsers(s);

    if (catalog == null) {
      return const Padding(
        padding: EdgeInsets.all(24),
        child: EmptyPanel(
          title: 'Carregando catálogo de permissões...',
          message: 'Obtendo módulos, funções operacionais e Regiões de Saúde administradas.',
        ),
      );
    }

    if (editableUsers.isEmpty) {
      return const Padding(
        padding: EdgeInsets.all(24),
        child: EmptyPanel(
          title: 'Nenhum outro usuário para configurar',
          message: 'Você não pode alterar as próprias permissões. Cadastre um usuário na aba Usuários primeiro.',
        ),
      );
    }

    final compact = MediaQuery.sizeOf(context).width < 600;
    final controls = Wrap(
      spacing: 10,
      runSpacing: 10,
      alignment: WrapAlignment.spaceBetween,
      crossAxisAlignment: WrapCrossAlignment.center,
      children: [
        Wrap(spacing: 8, runSpacing: 8, children: [
          ChoiceChip(
            label: const Text('Matriz individual'),
            selected: _permMode == _PermissionsMode.individual,
            onSelected: (_) => setState(() => _permMode = _PermissionsMode.individual),
          ),
          ChoiceChip(
            key: const Key('open_copy_permissions_button'),
            label: const Text('Copiar permissões'),
            selected: _permMode == _PermissionsMode.copy,
            onSelected: (_) => setState(() => _permMode = _PermissionsMode.copy),
          ),
          ChoiceChip(
            key: const Key('open_bulk_permissions_button'),
            label: const Text('Aplicar em massa'),
            selected: _permMode == _PermissionsMode.bulk,
            onSelected: (_) => setState(() => _permMode = _PermissionsMode.bulk),
          ),
        ]),
        if (_permMode == _PermissionsMode.individual)
          SizedBox(
            width: compact ? double.infinity : 320,
            child: SelectDropdown(
              dropdownKey: const Key('permissions_user_selector'),
              label: 'Usuário alvo (exceto própria conta)',
              expand: true,
              value: _selectedPermUserId?.toString(),
              options: [
                for (final u in editableUsers) SelectOption(u.id.toString(), '${u.name} (${u.login})'),
              ],
              onChanged: (v) {
                final parsed = int.tryParse(v);
                if (parsed != null && parsed != _selectedPermUserId) {
                  setState(() => _selectedPermUserId = parsed);
                  _loadUserPermissions(parsed);
                }
              },
            ),
          ),
      ],
    );

    final body = _permMode == _PermissionsMode.individual
        ? _buildIndividualPermissionsEditor(catalog)
        : (_permMode == _PermissionsMode.copy
            ? _buildCopyPermissionsPanel(s, editableUsers)
            : _buildBulkPermissionsPanel(catalog, editableUsers));

    if (compact) {
      return SingleChildScrollView(
        padding: const EdgeInsets.all(14),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Panel(padding: const EdgeInsets.all(12), child: controls),
          const SizedBox(height: 14),
          body,
        ]),
      );
    }

    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Container(
        width: double.infinity,
        padding: const EdgeInsets.fromLTRB(24, 14, 24, 14),
        decoration: const BoxDecoration(
          color: C.surface,
          border: Border(bottom: BorderSide(color: C.line)),
        ),
        child: controls,
      ),
      Expanded(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: body,
        ),
      ),
    ]);
  }

  Widget _buildIndividualPermissionsEditor(PermissionsCatalog catalog) {
    final allRegionCodes = [for (final r in catalog.regions) r.code];
    final hasMeioOeste = allRegionCodes.contains('42008');

    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Panel(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          PanelHead(
            'Módulos × Regiões de Saúde (CIR)',
            subtitle: 'Marque os módulos liberados e escolha quais CIRs o usuário poderá consultar em cada tela.',
          ),
          for (final module in catalog.modules)
            _buildModulePermissionRow(module, catalog.regions, allRegionCodes, hasMeioOeste),
        ]),
      ),
      const SizedBox(height: 16),
      Panel(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          PanelHead(
            'Funções operacionais',
            subtitle: 'Ações críticas controladas independentemente do acesso de leitura às telas.',
          ),
          for (final fn in catalog.functions)
            CheckboxListTile(
              key: Key('perm_function_${fn.id}'),
              contentPadding: EdgeInsets.zero,
              dense: true,
              controlAffinity: ListTileControlAffinity.leading,
              value: _selectedFunctions.contains(fn.id),
              onChanged: (checked) {
                setState(() {
                  if (checked == true) {
                    _selectedFunctions.add(fn.id);
                  } else {
                    _selectedFunctions.remove(fn.id);
                  }
                });
              },
              title: Text(fn.description, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
              subtitle: Text('${fn.detail} (${fn.code})', style: const TextStyle(fontSize: 12, color: C.muted)),
            ),
        ]),
      ),
      const SizedBox(height: 16),
      Align(
        alignment: Alignment.centerRight,
        child: FilledButton.icon(
          key: const Key('save_permissions_button'),
          onPressed: (_saving || _loadingUserPerms) ? null : _saveUserPermissions,
          icon: const Icon(Icons.save_outlined, size: 18),
          label: const Text('Salvar permissões'),
          style: FilledButton.styleFrom(
            backgroundColor: C.green,
            padding: const EdgeInsets.symmetric(horizontal: 22, vertical: 15),
            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
          ),
        ),
      ),
    ]);
  }

  Widget _buildModulePermissionRow(
    ModuleCatalogItem module,
    List<HealthRegionOption> regions,
    List<String> allRegionCodes,
    bool hasMeioOeste,
  ) {
    final selected = _moduleRegions[module.id] ?? <String>{};
    final enabled = selected.isNotEmpty;
    final showChips = regions.length <= 6 || _expandedModules.contains(module.id);

    return Container(
      margin: const EdgeInsets.only(bottom: 10),
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
        color: enabled ? C.green.withValues(alpha: .04) : C.bg,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: enabled ? C.green.withValues(alpha: .35) : C.line),
      ),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Wrap(
          spacing: 8,
          runSpacing: 6,
          alignment: WrapAlignment.spaceBetween,
          crossAxisAlignment: WrapCrossAlignment.center,
          children: [
            Row(mainAxisSize: MainAxisSize.min, children: [
              Checkbox(
                key: Key('perm_module_toggle_${module.id}'),
                value: enabled,
                onChanged: (checked) {
                  setState(() {
                    if (checked == true) {
                      final defaultCode = hasMeioOeste ? '42008' : (allRegionCodes.isNotEmpty ? allRegionCodes.first : '42008');
                      _moduleRegions[module.id] = {defaultCode};
                    } else {
                      _moduleRegions.remove(module.id);
                    }
                  });
                },
              ),
              Flexible(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(module.description, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14)),
                  Text(
                    '${module.groupName} · ${module.inMenu ? 'Menu lateral' : 'Perfil do Gestor'}',
                    style: const TextStyle(fontSize: 11, color: C.muted),
                  ),
                ]),
              ),
            ]),
            Wrap(spacing: 6, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
              _badge(
                selected.isEmpty
                    ? 'Sem acesso'
                    : (selected.length == regions.length ? 'Todas as ${regions.length} CIRs' : '${selected.length}/${regions.length} CIR(s)'),
                enabled ? C.statusNormal : C.muted,
              ),
              TextButton(
                key: Key('perm_module_all_cirs_${module.id}'),
                onPressed: allRegionCodes.isEmpty
                    ? null
                    : () => setState(() => _moduleRegions[module.id] = {...allRegionCodes}),
                child: Text('Todas as ${regions.length} CIRs', style: const TextStyle(fontSize: 12)),
              ),
              if (hasMeioOeste)
                TextButton(
                  key: Key('perm_module_meio_oeste_${module.id}'),
                  onPressed: () => setState(() => _moduleRegions[module.id] = {'42008'}),
                  child: const Text('Somente Meio Oeste', style: TextStyle(fontSize: 12)),
                ),
              if (regions.length > 6)
                TextButton(
                  onPressed: () {
                    setState(() {
                      if (_expandedModules.contains(module.id)) {
                        _expandedModules.remove(module.id);
                      } else {
                        _expandedModules.add(module.id);
                      }
                    });
                  },
                  child: Text(showChips ? 'Ocultar CIRs' : 'Escolher CIRs', style: const TextStyle(fontSize: 12)),
                ),
            ]),
          ],
        ),
        if (showChips && regions.isNotEmpty) ...[
          const SizedBox(height: 8),
          Wrap(
            spacing: 6,
            runSpacing: 6,
            children: [
              for (final region in regions)
                FilterChip(
                  key: Key('perm_module_${module.id}_cir_${region.code}'),
                  label: Text('${region.code} · ${region.name}', style: const TextStyle(fontSize: 11)),
                  selected: selected.contains(region.code),
                  onSelected: (isSelected) {
                    setState(() {
                      final set = _moduleRegions.putIfAbsent(module.id, () => <String>{});
                      if (isSelected) {
                        set.add(region.code);
                      } else {
                        set.remove(region.code);
                        if (set.isEmpty) _moduleRegions.remove(module.id);
                      }
                    });
                  },
                ),
            ],
          ),
        ],
      ]),
    );
  }

  Widget _buildCopyPermissionsPanel(AppState s, List<UserSummary> editableUsers) {
    final destinations = [for (final u in editableUsers) if (u.id != _copySourceUserId) u];
    return Panel(
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        const PanelHead(
          'Copiar permissões entre usuários',
          subtitle: 'Replique a matriz de módulos/CIRs e funções de um usuário modelo para um ou mais destinos.',
        ),
        SizedBox(
          width: 360,
          child: SelectDropdown(
            dropdownKey: const Key('copy_source_user_selector'),
            label: 'Usuário de origem (modelo)',
            expand: true,
            value: _copySourceUserId?.toString(),
            options: [for (final u in _users) SelectOption(u.id.toString(), '${u.name} (${u.login})')],
            onChanged: (v) {
              final id = int.tryParse(v);
              setState(() {
                _copySourceUserId = id;
                _copyTargetUserIds.remove(id);
              });
            },
          ),
        ),
        const SizedBox(height: 14),
        const Text('Modo da cópia', style: TextStyle(fontSize: 12, color: C.muted, fontWeight: FontWeight.w600)),
        const SizedBox(height: 6),
        Wrap(spacing: 8, children: [
          ChoiceChip(
            key: const Key('copy_mode_replace'),
            label: const Text('Igualar (substituir acessos atuais)'),
            selected: !_copyMerge,
            onSelected: (_) => setState(() => _copyMerge = false),
          ),
          ChoiceChip(
            key: const Key('copy_mode_merge'),
            label: const Text('Somar (manter atuais e adicionar)'),
            selected: _copyMerge,
            onSelected: (_) => setState(() => _copyMerge = true),
          ),
        ]),
        const SizedBox(height: 14),
        const Text('Usuários de destino', style: TextStyle(fontSize: 12, color: C.muted, fontWeight: FontWeight.w600)),
        const SizedBox(height: 6),
        if (destinations.isEmpty)
          const Text('Cadastre outro usuário para poder copiar permissões.', style: TextStyle(color: C.muted))
        else
          for (final u in destinations)
            CheckboxListTile(
              key: Key('copy_target_user_${u.id}'),
              dense: true,
              contentPadding: EdgeInsets.zero,
              controlAffinity: ListTileControlAffinity.leading,
              value: _copyTargetUserIds.contains(u.id),
              onChanged: (checked) {
                setState(() {
                  if (checked == true) {
                    _copyTargetUserIds.add(u.id);
                  } else {
                    _copyTargetUserIds.remove(u.id);
                  }
                });
              },
              title: Text(u.name, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13)),
              subtitle: Text('${u.login} · ${u.roleLabel}', style: const TextStyle(fontSize: 11, color: C.muted)),
            ),
        const SizedBox(height: 14),
        FilledButton.icon(
          key: const Key('copy_permissions_submit'),
          onPressed: _saving ? null : _submitCopyPermissions,
          icon: const Icon(Icons.copy_all_outlined, size: 18),
          label: const Text('Aplicar cópia de permissões'),
          style: FilledButton.styleFrom(backgroundColor: C.green),
        ),
      ]),
    );
  }

  Widget _buildBulkPermissionsPanel(PermissionsCatalog catalog, List<UserSummary> editableUsers) {
    final allRegionCodes = [for (final r in catalog.regions) r.code];
    return Panel(
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        const PanelHead(
          'Aplicar permissões em massa',
          subtitle: 'Libere ou retire rapidamente módulos/CIRs e funções para vários usuários de uma vez.',
        ),
        Wrap(spacing: 8, children: [
          ChoiceChip(
            key: const Key('bulk_mode_grant'),
            label: const Text('Liberar acessos'),
            selected: _bulkGrant,
            onSelected: (_) => setState(() => _bulkGrant = true),
          ),
          ChoiceChip(
            key: const Key('bulk_mode_revoke'),
            label: const Text('Retirar acessos'),
            selected: !_bulkGrant,
            onSelected: (_) => setState(() => _bulkGrant = false),
          ),
        ]),
        const SizedBox(height: 14),
        const Text('Usuários selecionados', style: TextStyle(fontSize: 12, color: C.muted, fontWeight: FontWeight.w600)),
        for (final u in editableUsers)
          CheckboxListTile(
            key: Key('bulk_target_user_${u.id}'),
            dense: true,
            contentPadding: EdgeInsets.zero,
            controlAffinity: ListTileControlAffinity.leading,
            value: _bulkUserIds.contains(u.id),
            onChanged: (checked) {
              setState(() {
                if (checked == true) {
                  _bulkUserIds.add(u.id);
                } else {
                  _bulkUserIds.remove(u.id);
                }
              });
            },
            title: Text(u.name, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13)),
            subtitle: Text('${u.login} · ${u.roleLabel}', style: const TextStyle(fontSize: 11, color: C.muted)),
          ),
        const SizedBox(height: 12),
        const Text('Módulos', style: TextStyle(fontSize: 12, color: C.muted, fontWeight: FontWeight.w600)),
        const SizedBox(height: 6),
        Wrap(spacing: 6, runSpacing: 6, children: [
          for (final m in catalog.modules)
            FilterChip(
              key: Key('bulk_module_${m.id}'),
              label: Text(m.description, style: const TextStyle(fontSize: 12)),
              selected: _bulkModuleIds.contains(m.id),
              onSelected: (selected) {
                setState(() {
                  if (selected) {
                    _bulkModuleIds.add(m.id);
                  } else {
                    _bulkModuleIds.remove(m.id);
                  }
                });
              },
            ),
        ]),
        const SizedBox(height: 12),
        Wrap(spacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: [
          const Text('Regiões de Saúde (CIR)', style: TextStyle(fontSize: 12, color: C.muted, fontWeight: FontWeight.w600)),
          TextButton(
            onPressed: () => setState(() => _bulkRegionCodes..clear()..addAll(allRegionCodes)),
            child: Text('Todas as ${catalog.regions.length} CIRs', style: const TextStyle(fontSize: 12)),
          ),
          if (allRegionCodes.contains('42008'))
            TextButton(
              onPressed: () => setState(() => _bulkRegionCodes..clear()..add('42008')),
              child: const Text('Somente Meio Oeste', style: const TextStyle(fontSize: 12)),
            ),
        ]),
        Wrap(spacing: 6, runSpacing: 6, children: [
          for (final r in catalog.regions)
            FilterChip(
              label: Text('${r.code} · ${r.name}', style: const TextStyle(fontSize: 11)),
              selected: _bulkRegionCodes.contains(r.code),
              onSelected: (selected) {
                setState(() {
                  if (selected) {
                    _bulkRegionCodes.add(r.code);
                  } else {
                    _bulkRegionCodes.remove(r.code);
                  }
                });
              },
            ),
        ]),
        const SizedBox(height: 12),
        const Text('Funções operacionais', style: TextStyle(fontSize: 12, color: C.muted, fontWeight: FontWeight.w600)),
        for (final fn in catalog.functions)
          CheckboxListTile(
            key: Key('bulk_function_${fn.id}'),
            dense: true,
            contentPadding: EdgeInsets.zero,
            controlAffinity: ListTileControlAffinity.leading,
            value: _bulkFunctionIds.contains(fn.id),
            onChanged: (checked) {
              setState(() {
                if (checked == true) {
                  _bulkFunctionIds.add(fn.id);
                } else {
                  _bulkFunctionIds.remove(fn.id);
                }
              });
            },
            title: Text(fn.description, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13)),
          ),
        const SizedBox(height: 14),
        FilledButton.icon(
          key: const Key('bulk_permissions_submit'),
          onPressed: _saving ? null : _submitBulkPermissions,
          icon: Icon(_bulkGrant ? Icons.add_task : Icons.remove_circle_outline, size: 18),
          label: Text(_bulkGrant ? 'Liberar em massa' : 'Retirar em massa'),
          style: FilledButton.styleFrom(backgroundColor: _bulkGrant ? C.green : C.statusCritical),
        ),
      ]),
    );
  }

  Widget _badge(String text, Color color) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
        decoration: BoxDecoration(color: color.withValues(alpha: .12), borderRadius: BorderRadius.circular(14)),
        child: Text(text, style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: color)),
      );
}
