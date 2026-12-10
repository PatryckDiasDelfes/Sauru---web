import 'package:flutter/material.dart';
import 'data.dart';
import 'services/api_client.dart';

class AgentChatMessage {
  final bool isUser;
  final String text;
  final DateTime timestamp;
  final String? mode;
  final List<AgentToolTrace> toolsExecuted;
  final AgentSuggestedAction? suggestedAction;
  final bool guardrailApplied;
  final List<String> followUpSuggestions;
  final AgentSuggestedRegion? suggestedRegionSwitch;

  const AgentChatMessage({
    required this.isUser,
    required this.text,
    required this.timestamp,
    this.mode,
    this.toolsExecuted = const [],
    this.suggestedAction,
    this.guardrailApplied = false,
    this.followUpSuggestions = const [],
    this.suggestedRegionSwitch,
  });
}

class AppState extends ChangeNotifier {
  final SauruApiClient api;

  ManagerProfile? currentUser;
  bool authBusy = false;
  String? authError;

  PageId page = PageId.overview;
  String selectedRegionId = '42008';
  String bedType = BedTypes.adultIcu;
  String referenceMonth = '2026-06';

  List<RegionSummary> regions = const [];
  RegionalOverview? overview;
  String? selectedMunicipalityId;
  String? destinationMunicipalityId;
  int transferBedCount = 2;

  List<ReceiverMunicipality> receivers = const [];
  TransferSimulation? simulation;
  MunicipalityForecast? forecast;
  MunicipalityDetail? municipalityDetail;
  DataGovernance? governance;
  List<TransferDecisionRecord> decisions = const [];

  bool loadingOverview = false;
  bool loadingSubView = false;
  bool simulating = false;
  bool deciding = false;
  bool resetting = false;
  bool agentBusy = false;
  String? errorMessage;
  String? statusMessage;

  final List<AgentChatMessage> agentMessages = [];
  AgentConversationContext? agentConversationContext;
  bool agentIsLocalMode = false;

  AppState({SauruApiClient? apiClient}) : api = apiClient ?? HttpSauruApiClient() {
    api.onUnauthorized = _handleUnauthorized;
  }

  bool get isAuthenticated => currentUser != null;

  bool hasModule(int moduleId, [String? regionCode]) {
    final user = currentUser;
    if (user == null) return false;
    final targetRegion = regionCode ?? selectedRegionId;
    return user.permissions.any((p) => p.moduleId == moduleId && p.healthRegionId == targetRegion);
  }

  bool hasAnyModule(int moduleId) {
    final user = currentUser;
    if (user == null) return false;
    return user.permissions.any((p) => p.moduleId == moduleId);
  }

  bool hasFunction(int functionId) {
    final user = currentUser;
    if (user == null) return false;
    return user.functions.contains(functionId);
  }

  List<PageId> get allowedPages => [
        for (final item in nav)
          if (hasAnyModule(AppModules.forPage(item.id))) item.id,
      ];

  List<String> allowedRegionCodesForModule(int moduleId) {
    final user = currentUser;
    if (user == null) return const [];
    final codes = <String>{
      for (final p in user.permissions)
        if (p.moduleId == moduleId && p.healthRegionId.isNotEmpty) p.healthRegionId,
    }.toList()
      ..sort();
    return codes;
  }

  List<RegionSummary> get allowedRegionsForCurrentPage {
    final user = currentUser;
    if (user == null) return const [];
    final moduleId = AppModules.forPage(page);
    final allowedCodes = {
      for (final p in user.permissions)
        if (p.moduleId == moduleId) p.healthRegionId,
    };
    return regions.where((r) => allowedCodes.contains(r.regionId)).toList();
  }

  bool get canManageUsers => hasAnyModule(AppModules.users);
  bool get canManagePermissions => canManageUsers && hasFunction(AppFunctions.managePermissions);
  bool get canUseAssistant => hasFunction(AppFunctions.useAssistantAgent);
  bool get canResetDemo => hasFunction(AppFunctions.resetDemo);
  bool get canRunSimulation => hasFunction(AppFunctions.runSimulation);
  bool get canApproveTransfer => hasFunction(AppFunctions.approveTransfer);
  bool get canRejectTransfer => hasFunction(AppFunctions.rejectTransfer);
  bool get canViewDecisionHistory => hasFunction(AppFunctions.viewDecisionHistory);

  bool _canFetchOverviewFor(String regionId) =>
      hasModule(AppModules.overview, regionId) || hasModule(AppModules.map, regionId);

  String _pickAllowedRegionForPage(PageId targetPage) {
    final moduleId = AppModules.forPage(targetPage);
    final allowedCodes = allowedRegionCodesForModule(moduleId);
    final defaultCode = currentUser?.defaultRegionCode;

    if (allowedCodes.contains(selectedRegionId)) return selectedRegionId;
    if (defaultCode != null && allowedCodes.contains(defaultCode)) return defaultCode;

    final loadedMatch = regions.where((r) => allowedCodes.contains(r.regionId));
    if (loadedMatch.isNotEmpty) return loadedMatch.first.regionId;
    if (allowedCodes.isNotEmpty) return allowedCodes.first;
    if (defaultCode != null && defaultCode.isNotEmpty) return defaultCode;
    if (regions.isNotEmpty) return regions.first.regionId;
    return '42008';
  }

  List<MunicipalitySummary> get municipalities => overview?.municipalities ?? const [];

  MunicipalitySummary? get selectedMunicipality {
    final list = municipalities;
    if (list.isEmpty) return null;
    if (selectedMunicipalityId != null) {
      for (final m in list) {
        if (m.municipalityId == selectedMunicipalityId) return m;
      }
    }
    return list.first;
  }

  String? get activeTerritoryHub {
    final map = overview?.territoryMap ?? const [];
    for (final t in map) {
      if (t.primaryRegionId == selectedRegionId) return t.hub;
    }
    return map.isNotEmpty ? map.first.hub : null;
  }

  int get criticalAlertCount => overview?.kpis.criticalAlerts ?? 0;

  void clearMessages() {
    errorMessage = null;
    statusMessage = null;
    notifyListeners();
  }

  void _handleUnauthorized() {
    currentUser = null;
    overview = null;
    regions = const [];
    receivers = const [];
    simulation = null;
    forecast = null;
    municipalityDetail = null;
    governance = null;
    decisions = const [];
    agentMessages.clear();
    agentConversationContext = null;
    agentIsLocalMode = false;
    authError = 'Sessão encerrada. Faça login novamente para continuar.';
    notifyListeners();
  }

  Future<bool> login(String identifier, String password) async {
    authBusy = true;
    authError = null;
    notifyListeners();
    try {
      final result = await api.login(identifier, password);
      try {
        currentUser = await api.getMe();
      } catch (_) {
        currentUser = ManagerProfile(
          id: 0,
          login: identifier.trim(),
          name: result.name,
          email: result.email,
          role: result.role,
          defaultRegionCode: result.defaultRegionCode,
          permissions: result.permissions,
          functions: result.functions,
        );
      }
      final pages = allowedPages;
      page = pages.isNotEmpty ? pages.first : PageId.overview;
      selectedRegionId = _pickAllowedRegionForPage(page);
      authBusy = false;
      notifyListeners();
      await loadInitialData();
      return true;
    } on ApiException catch (e) {
      authError = e.message;
      authBusy = false;
      notifyListeners();
      return false;
    } catch (_) {
      authError = 'Não foi possível conectar à API do SAURU. Verifique a conexão.';
      authBusy = false;
      notifyListeners();
      return false;
    }
  }

  Future<void> logout() async {
    try {
      await api.logout();
    } catch (_) {
      // Clear local session even if server logout fails.
    }
    currentUser = null;
    overview = null;
    regions = const [];
    receivers = const [];
    simulation = null;
    forecast = null;
    municipalityDetail = null;
    governance = null;
    decisions = const [];
    agentMessages.clear();
    agentConversationContext = null;
    agentIsLocalMode = false;
    errorMessage = null;
    statusMessage = null;
    authError = null;
    notifyListeners();
  }

  Future<void> loadInitialData() async {
    if (!isAuthenticated) return;
    loadingOverview = true;
    errorMessage = null;
    notifyListeners();
    try {
      regions = await api.getRegions(bedType: bedType, month: referenceMonth);
      final pages = allowedPages;
      if (pages.isNotEmpty && !pages.contains(page)) {
        page = pages.first;
      }
      selectedRegionId = _pickAllowedRegionForPage(page);
      if (_canFetchOverviewFor(selectedRegionId)) {
        await _fetchOverview();
      } else {
        overview = null;
      }
    } on ApiException catch (e) {
      errorMessage = e.message;
    } catch (_) {
      errorMessage = 'Não foi possível carregar os dados regionais.';
    } finally {
      loadingOverview = false;
      notifyListeners();
    }
    if (isAuthenticated) {
      await _loadActivePageData();
    }
  }

  Future<void> _fetchOverview() async {
    overview = await api.getRegionalOverview(
      selectedRegionId,
      bedType: bedType,
      month: referenceMonth,
    );
    final list = overview!.municipalities;
    if (list.isEmpty) {
      selectedMunicipalityId = null;
      destinationMunicipalityId = null;
      return;
    }
    final stillValid = selectedMunicipalityId != null &&
        list.any((m) => m.municipalityId == selectedMunicipalityId);
    if (!stillValid) {
      selectedMunicipalityId = overview!.alerts.isNotEmpty
          ? overview!.alerts.first.municipalityId
          : list.first.municipalityId;
    }
    _syncDestinationWithRegion();
  }

  void _syncDestinationWithRegion() {
    final list = municipalities;
    final currentDestValid = destinationMunicipalityId != null &&
        destinationMunicipalityId != selectedMunicipalityId &&
        list.any((m) => m.municipalityId == destinationMunicipalityId);
    if (currentDestValid) return;

    if (receivers.isNotEmpty && receivers.first.municipalityId != selectedMunicipalityId) {
      destinationMunicipalityId = receivers.first.municipalityId;
      return;
    }
    for (final m in list) {
      if (m.municipalityId != selectedMunicipalityId) {
        destinationMunicipalityId = m.municipalityId;
        return;
      }
    }
    destinationMunicipalityId = null;
  }

  Future<void> go(PageId target) async {
    if (!hasAnyModule(AppModules.forPage(target))) return;
    page = target;
    errorMessage = null;
    final nextRegion = _pickAllowedRegionForPage(target);
    if (nextRegion != selectedRegionId) {
      selectedRegionId = nextRegion;
      selectedMunicipalityId = null;
      destinationMunicipalityId = null;
      simulation = null;
      receivers = const [];
      await reloadAll();
      return;
    }
    notifyListeners();
    await _loadActivePageData();
  }

  Future<void> selectRegion(String regionId) async {
    if (!hasModule(AppModules.forPage(page), regionId)) return;
    if (regionId == selectedRegionId && overview != null) return;
    selectedRegionId = regionId;
    selectedMunicipalityId = null;
    destinationMunicipalityId = null;
    simulation = null;
    receivers = const [];
    await reloadAll();
  }

  Future<void> selectTerritoryHub(String hubName) async {
    final territories = overview?.territoryMap ?? const [];
    for (final t in territories) {
      if (t.hub == hubName && t.primaryRegionId.isNotEmpty) {
        await selectRegion(t.primaryRegionId);
        return;
      }
    }
  }

  Future<void> setBedType(String newBedType) async {
    if (newBedType == bedType) return;
    bedType = newBedType;
    simulation = null;
    await loadInitialData();
  }

  Future<void> openMunicipality(String municipalityId, {PageId target = PageId.cities}) async {
    if (!hasModule(AppModules.forPage(target), selectedRegionId)) return;
    selectedMunicipalityId = municipalityId;
    _syncDestinationWithRegion();
    page = target;
    notifyListeners();
    await _loadActivePageData();
  }

  Future<void> openSimulationForMunicipality(String originId, {String? preferredDestinationId, int? beds}) async {
    if (!hasModule(AppModules.planning, selectedRegionId)) return;
    selectedMunicipalityId = originId;
    if (preferredDestinationId != null) {
      destinationMunicipalityId = preferredDestinationId;
    }
    if (beds != null && beds > 0) {
      transferBedCount = beds;
    }
    page = PageId.planning;
    notifyListeners();
    await _loadPlanningData(keepDestination: preferredDestinationId != null);
  }

  Future<void> setSelectedMunicipality(String municipalityId) async {
    if (municipalityId == selectedMunicipalityId) return;
    selectedMunicipalityId = municipalityId;
    _syncDestinationWithRegion();
    notifyListeners();
    await _loadActivePageData();
  }

  Future<void> selectPlanningOrigin(String originId) async {
    if (originId == selectedMunicipalityId) return;
    selectedMunicipalityId = originId;
    destinationMunicipalityId = null;
    notifyListeners();
    await _loadPlanningData(keepDestination: false);
  }

  Future<void> selectPlanningDestination(String destinationId) async {
    if (destinationId == destinationMunicipalityId) return;
    destinationMunicipalityId = destinationId;
    notifyListeners();
    await runSimulation();
  }

  Future<void> setTransferBedCount(int count) async {
    final safe = count < 1 ? 1 : count;
    if (safe == transferBedCount && simulation != null) return;
    transferBedCount = safe;
    notifyListeners();
    await runSimulation();
  }

  Future<void> reloadAll() async {
    if (!isAuthenticated) return;
    loadingOverview = true;
    errorMessage = null;
    notifyListeners();
    try {
      if (_canFetchOverviewFor(selectedRegionId)) {
        await _fetchOverview();
      } else {
        overview = null;
      }
    } on ApiException catch (e) {
      errorMessage = e.message;
    } catch (_) {
      errorMessage = 'Falha ao atualizar os dados da região.';
    } finally {
      loadingOverview = false;
      notifyListeners();
    }
    if (isAuthenticated) {
      await _loadActivePageData();
    }
  }

  Future<void> _loadActivePageData() async {
    if (!isAuthenticated) return;
    switch (page) {
      case PageId.overview:
        if (overview == null && hasModule(AppModules.overview, selectedRegionId)) {
          await _fetchOverview();
          notifyListeners();
        }
        return;
      case PageId.map:
        if (hasModule(AppModules.map, selectedRegionId)) {
          await _loadReceivers();
        }
      case PageId.forecasts:
        if (hasModule(AppModules.forecasts, selectedRegionId)) {
          await _loadForecast();
        }
      case PageId.cities:
        if (hasModule(AppModules.cities, selectedRegionId)) {
          await _loadMunicipalityDetail();
        }
      case PageId.planning:
        if (hasModule(AppModules.planning, selectedRegionId)) {
          await _loadPlanningData(keepDestination: destinationMunicipalityId != null);
        }
      case PageId.data:
        if (hasAnyModule(AppModules.data)) {
          await _loadGovernance();
        }
    }
  }

  Future<void> _loadReceivers() async {
    final originId = selectedMunicipality?.municipalityId;
    if (originId == null) {
      receivers = const [];
      notifyListeners();
      return;
    }
    loadingSubView = true;
    notifyListeners();
    try {
      receivers = await api.getReceivers(originId, bedType: bedType, month: referenceMonth);
    } on ApiException catch (e) {
      errorMessage = e.message;
      receivers = const [];
    } catch (_) {
      receivers = const [];
    } finally {
      loadingSubView = false;
      notifyListeners();
    }
  }

  Future<void> _loadForecast() async {
    loadingSubView = true;
    notifyListeners();
    try {
      forecast = await api.getMunicipalityForecast(
        selectedRegionId,
        municipalityId: selectedMunicipality?.municipalityId,
        bedType: bedType,
        month: referenceMonth,
      );
    } on ApiException catch (e) {
      errorMessage = e.message;
    } catch (_) {
      errorMessage = 'Não foi possível carregar a previsão de 7 dias.';
    } finally {
      loadingSubView = false;
      notifyListeners();
    }
  }

  Future<void> _loadMunicipalityDetail() async {
    final munId = selectedMunicipality?.municipalityId;
    if (munId == null) {
      municipalityDetail = null;
      notifyListeners();
      return;
    }
    loadingSubView = true;
    notifyListeners();
    try {
      municipalityDetail = await api.getMunicipalityDetail(
        munId,
        bedType: bedType,
        month: referenceMonth,
      );
    } on ApiException catch (e) {
      errorMessage = e.message;
    } catch (_) {
      errorMessage = 'Não foi possível carregar o diagnóstico municipal.';
    } finally {
      loadingSubView = false;
      notifyListeners();
    }
  }

  Future<void> _loadPlanningData({required bool keepDestination}) async {
    final originId = selectedMunicipality?.municipalityId;
    if (originId == null) {
      receivers = const [];
      simulation = null;
      notifyListeners();
      return;
    }
    loadingSubView = true;
    notifyListeners();
    try {
      receivers = await api.getReceivers(originId, bedType: bedType, month: referenceMonth);
      final destStillValid = keepDestination &&
          destinationMunicipalityId != null &&
          destinationMunicipalityId != originId &&
          (receivers.any((r) => r.municipalityId == destinationMunicipalityId) ||
              municipalities.any((m) => m.municipalityId == destinationMunicipalityId));

      if (!destStillValid) {
        if (receivers.isNotEmpty) {
          destinationMunicipalityId = receivers.first.municipalityId;
        } else {
          _syncDestinationWithRegion();
        }
      }
    } on ApiException catch (e) {
      errorMessage = e.message;
      receivers = const [];
    } catch (_) {
      receivers = const [];
    } finally {
      loadingSubView = false;
      notifyListeners();
    }
    if (canRunSimulation) {
      await runSimulation();
    } else {
      simulation = null;
      notifyListeners();
    }
  }

  Future<void> runSimulation() async {
    if (!canRunSimulation || !hasModule(AppModules.planning, selectedRegionId)) {
      simulation = null;
      notifyListeners();
      return;
    }
    final originId = selectedMunicipality?.municipalityId;
    final destId = destinationMunicipalityId;
    if (originId == null || destId == null || originId == destId) {
      simulation = null;
      notifyListeners();
      return;
    }
    simulating = true;
    errorMessage = null;
    notifyListeners();
    try {
      simulation = await api.simulateTransfer(
        originId: originId,
        destinationId: destId,
        bedType: bedType,
        bedCount: transferBedCount,
        referenceMonth: referenceMonth,
      );
    } on ApiException catch (e) {
      errorMessage = e.message;
      simulation = null;
    } catch (_) {
      errorMessage = 'Não foi possível executar a simulação de transferência.';
    } finally {
      simulating = false;
      notifyListeners();
    }
  }

  Future<TransferDecisionRecord?> submitDecision(String decision, {String? note}) async {
    if (decision == 'approved' && !canApproveTransfer) return null;
    if (decision == 'rejected' && !canRejectTransfer) return null;
    if (!hasModule(AppModules.planning, selectedRegionId)) return null;

    final originId = selectedMunicipality?.municipalityId;
    final destId = destinationMunicipalityId;
    if (originId == null || destId == null || originId == destId) return null;

    deciding = true;
    errorMessage = null;
    statusMessage = null;
    notifyListeners();
    try {
      final record = await api.recordTransferDecision(
        originId: originId,
        destinationId: destId,
        bedType: bedType,
        bedCount: transferBedCount,
        decision: decision,
        referenceMonth: referenceMonth,
        note: note,
      );
      statusMessage = decision == 'approved'
          ? 'Transferência aprovada (Simulado): ${record.originName} (${fmtPercent(record.originRateBefore)} → ${fmtPercent(record.originRateAfter)}) e ${record.destinationName} (${fmtPercent(record.destinationRateBefore)} → ${fmtPercent(record.destinationRateAfter)}).'
          : 'Sugestão recusada. A ocupação dos municípios foi mantida inalterada.';
      if (_canFetchOverviewFor(selectedRegionId)) {
        await _fetchOverview();
      }
      await _loadPlanningData(keepDestination: true);
      return record;
    } on ApiException catch (e) {
      errorMessage = e.message;
      return null;
    } catch (_) {
      errorMessage = 'Não foi possível registrar a decisão do gestor.';
      return null;
    } finally {
      deciding = false;
      notifyListeners();
    }
  }

  Future<void> _loadGovernance() async {
    loadingSubView = true;
    notifyListeners();
    try {
      governance = await api.getDataGovernance(month: referenceMonth);
      if (canViewDecisionHistory) {
        decisions = await api.getTransferDecisions(regionId: selectedRegionId);
      } else {
        decisions = const [];
      }
    } on ApiException catch (e) {
      errorMessage = e.message;
    } catch (_) {
      errorMessage = 'Não foi possível carregar os metadados de governança.';
    } finally {
      loadingSubView = false;
      notifyListeners();
    }
  }

  Future<DemoResetResult?> resetDemo() async {
    if (!canResetDemo) return null;
    resetting = true;
    errorMessage = null;
    statusMessage = null;
    notifyListeners();
    try {
      final result = await api.resetDemo();
      statusMessage = result.message.isNotEmpty
          ? result.message
          : 'Cenário demonstrativo restaurado com sucesso.';
      if (_canFetchOverviewFor(selectedRegionId)) {
        await _fetchOverview();
      }
      await _loadActivePageData();
      return result;
    } on ApiException catch (e) {
      errorMessage = e.message;
      return null;
    } catch (_) {
      errorMessage = 'Não foi possível resetar o cenário demonstrativo.';
      return null;
    } finally {
      resetting = false;
      notifyListeners();
    }
  }

  Future<void> refreshAgentStatus() async {
    if (!canUseAssistant) return;
    try {
      final status = await api.getAgentStatus();
      if (agentIsLocalMode != status.isLocalFallback) {
        agentIsLocalMode = status.isLocalFallback;
        notifyListeners();
      }
    } catch (_) {
      // Keep current status indicator without disrupting the chat UI.
    }
  }

  void clearAgentConversation() {
    agentMessages.clear();
    agentConversationContext = null;
    notifyListeners();
  }

  Future<void> sendAgentMessage(String rawText) async {
    if (!canUseAssistant) return;
    final text = rawText.trim();
    if (text.isEmpty || agentBusy) return;

    agentMessages.add(AgentChatMessage(isUser: true, text: text, timestamp: DateTime.now()));
    agentBusy = true;
    notifyListeners();

    try {
      final result = await api.sendAgentMessage(
        message: text,
        regionId: selectedRegionId,
        referenceMonth: referenceMonth,
        bedType: bedType,
        originMunicipalityId: selectedMunicipality?.municipalityId,
        conversationContext: agentConversationContext,
      );
      if (result.conversationContext != null) {
        agentConversationContext = result.conversationContext;
      }
      agentIsLocalMode = !result.isLiveLlm;
      agentMessages.add(AgentChatMessage(
        isUser: false,
        text: result.reply,
        timestamp: DateTime.now(),
        mode: result.mode,
        toolsExecuted: result.toolsExecuted,
        suggestedAction: result.suggestedAction,
        guardrailApplied: result.guardrailApplied,
        followUpSuggestions: result.followUpSuggestions,
        suggestedRegionSwitch: result.suggestedRegionSwitch,
      ));
    } on ApiException catch (e) {
      agentMessages.add(AgentChatMessage(
        isUser: false,
        text: 'Não foi possível consultar o assistente: ${e.message}',
        timestamp: DateTime.now(),
      ));
    } catch (_) {
      agentMessages.add(AgentChatMessage(
        isUser: false,
        text: 'Erro de comunicação com o serviço do Agente IA.',
        timestamp: DateTime.now(),
      ));
    } finally {
      agentBusy = false;
      notifyListeners();
    }
  }

  Future<void> applySuggestedAction(AgentSuggestedAction action) async {
    final targetRegion = (action.regionId != null && action.regionId!.isNotEmpty)
        ? action.regionId!
        : selectedRegionId;
    if (!hasModule(AppModules.planning, targetRegion)) return;
    var needsOverviewReload = false;
    if (targetRegion != selectedRegionId) {
      selectedRegionId = targetRegion;
      needsOverviewReload = true;
    }
    if (action.bedType.isNotEmpty && action.bedType != bedType) {
      bedType = action.bedType;
      needsOverviewReload = true;
    }
    if (action.referenceMonth.isNotEmpty && action.referenceMonth != referenceMonth) {
      referenceMonth = action.referenceMonth;
      needsOverviewReload = true;
    }
    selectedMunicipalityId = action.originId;
    destinationMunicipalityId = action.destinationId;
    transferBedCount = action.bedCount > 0 ? action.bedCount : 1;
    page = PageId.planning;
    notifyListeners();

    if (needsOverviewReload && _canFetchOverviewFor(selectedRegionId)) {
      await _fetchOverview();
    }
    await _loadPlanningData(keepDestination: true);
  }
}

class AppScope extends InheritedNotifier<AppState> {
  const AppScope({super.key, required AppState state, required super.child}) : super(notifier: state);

  static AppState of(BuildContext ctx) => ctx.dependOnInheritedWidgetOfExactType<AppScope>()!.notifier!;
}
