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

typedef _SimulationScenario = ({
  String regionId,
  String originId,
  String destinationId,
  String bedType,
  String referenceMonth,
  int bedCount,
});

class AppState extends ChangeNotifier {
  final SauruApiClient api;

  ManagerProfile? currentUser;
  bool authBusy = false;
  String? authError;

  PageId page = PageId.overview;
  String selectedRegionId = '42008';
  String bedType = BedTypes.adultIcu;
  String? _referenceMonth;
  String? get referenceMonth => _monthsLoaded ? _referenceMonth : null;
  String get referenceMonthLabel {
    final month = referenceMonth;
    return month == null ? 'Sem competência' : fmtMonthLabel(month);
  }
  List<String> availableMonths = const [];
  bool _monthsLoaded = false;
  bool get noAvailableMonths => _monthsLoaded && availableMonths.isEmpty;

  List<RegionSummary> regions = const [];
  bool _regionsLoaded = false;
  RegionalOverview? overview;
  String? selectedMunicipalityId;
  String? destinationMunicipalityId;
  int transferBedCount = 2;

  List<ReceiverMunicipality> receivers = const [];
  TransferSimulation? _simulation;
  _SimulationScenario? _simulatedScenario;
  int _simulationVersion = 0;
  int _regionalLoadVersion = 0;
  int _subViewLoadVersion = 0;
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

  TransferSimulation? get simulation => _simulatedScenario == _selectedSimulationScenario ? _simulation : null;

  ({ManagerProfile? user, String regionId, String bedType, String? referenceMonth}) get _regionalScope => (
        user: currentUser,
        regionId: selectedRegionId,
        bedType: bedType,
        referenceMonth: referenceMonth,
      );

  _SimulationScenario? get _selectedSimulationScenario {
    final originId = selectedMunicipality?.municipalityId;
    final destinationId = destinationMunicipalityId;
    final regionalOverview = overview;
    if (originId == null || destinationId == null || originId == destinationId ||
        regionalOverview == null || regionalOverview.region.regionId != selectedRegionId ||
        regionalOverview.bedType != bedType || regionalOverview.referenceMonth != referenceMonth) {
      return null;
    }
    return (
      regionId: selectedRegionId,
      originId: originId,
      destinationId: destinationId,
      bedType: bedType,
      referenceMonth: regionalOverview.referenceMonth,
      bedCount: transferBedCount,
    );
  }

  void _invalidateSimulation() {
    _simulationVersion++;
    _simulation = null;
    _simulatedScenario = null;
    simulating = false;
  }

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

  void _clearRegionalViews() {
    overview = null;
    receivers = const [];
    _invalidateSimulation();
    _subViewLoadVersion++;
    loadingSubView = false;
    forecast = null;
    municipalityDetail = null;
    governance = null;
    decisions = const [];
  }

  void _clearSessionData() {
    currentUser = null;
    _regionalLoadVersion++;
    _clearRegionalViews();
    loadingOverview = false;
    regions = const [];
    _regionsLoaded = false;
    availableMonths = const [];
    _monthsLoaded = false;
    _referenceMonth = null;
    selectedMunicipalityId = null;
    destinationMunicipalityId = null;
    agentMessages.clear();
    agentConversationContext = null;
    agentIsLocalMode = false;
  }

  void _handleUnauthorized() {
    _clearSessionData();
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
    _clearSessionData();
    errorMessage = null;
    statusMessage = null;
    authError = null;
    notifyListeners();
  }

  Future<void> loadInitialData() => _loadRegionalData(loadRegions: true);

  Future<void> reloadAll() => _loadRegionalData();

  Future<void> _loadRegionalData({
    bool loadRegions = false,
    bool refreshMonths = true,
    AgentSuggestedAction? suggestedAction,
  }) async {
    if (!isAuthenticated) return;
    final request = ++_regionalLoadVersion;
    bool isCurrent() => request == _regionalLoadVersion;
    _clearRegionalViews();
    if (refreshMonths) {
      availableMonths = const [];
      _monthsLoaded = false;
    }
    loadingOverview = true;
    errorMessage = null;
    notifyListeners();
    try {
      if (loadRegions || !_regionsLoaded) {
        final catalog = await api.getRegions(bedType: bedType);
        if (!isCurrent()) return;
        regions = catalog;
        _regionsLoaded = true;
        final pages = allowedPages;
        if (pages.isNotEmpty && !pages.contains(page)) page = pages.first;
        selectedRegionId = _pickAllowedRegionForPage(page);
      }

      if (!hasModule(AppModules.forPage(page), selectedRegionId)) return;
      final requestedMonth = suggestedAction?.referenceMonth;
      if (refreshMonths) {
        final months = await api.getAvailableMonths(selectedRegionId, bedType: bedType);
        if (!isCurrent()) return;
        availableMonths = List.unmodifiable(months);
        _monthsLoaded = true;
        final preferred = requestedMonth == null || requestedMonth.isEmpty
            ? _referenceMonth
            : requestedMonth;
        _referenceMonth = months.contains(preferred)
            ? preferred
            : (months.isEmpty ? null : months.first);
      }

      if (suggestedAction != null) {
        if (referenceMonth != null &&
            (requestedMonth == null || requestedMonth.isEmpty || requestedMonth == referenceMonth)) {
          selectedMunicipalityId = suggestedAction.originId;
          destinationMunicipalityId = suggestedAction.destinationId;
          transferBedCount = suggestedAction.bedCount > 0 ? suggestedAction.bedCount : 1;
        } else {
          statusMessage = 'A competência da sugestão está indisponível para este recorte.';
        }
      }

      if (referenceMonth != null && _canFetchOverviewFor(selectedRegionId)) {
        await _fetchOverview();
      }
    } on ApiException catch (e) {
      if (isCurrent()) errorMessage = e.message;
    } catch (_) {
      if (isCurrent()) errorMessage = 'Não foi possível carregar os dados regionais.';
    } finally {
      if (isCurrent()) {
        if (!_monthsLoaded) _referenceMonth = null;
        loadingOverview = false;
        notifyListeners();
      }
    }
    if (isCurrent()) await _loadActivePageData();
  }

  Future<void> _fetchOverview() async {
    final scope = _regionalScope;
    final version = _regionalLoadVersion;
    final regionalOverview = await api.getRegionalOverview(
      scope.regionId,
      bedType: scope.bedType,
      month: scope.referenceMonth,
    );
    if (version != _regionalLoadVersion || scope != _regionalScope) return;

    final previousScenario = _selectedSimulationScenario;
    overview = regionalOverview;
    final list = overview!.municipalities;
    if (list.isEmpty) {
      selectedMunicipalityId = null;
      destinationMunicipalityId = null;
      _invalidateSimulation();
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
    if (previousScenario != _selectedSimulationScenario) _invalidateSimulation();
  }

  void _syncDestinationWithRegion({bool allowFallback = false}) {
    final list = municipalities;
    final currentDestValid = destinationMunicipalityId != null &&
        destinationMunicipalityId != selectedMunicipalityId &&
        list.any((m) => m.municipalityId == destinationMunicipalityId);
    if (currentDestValid) return;

    destinationMunicipalityId = null;
    if (!allowFallback) return;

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
  }

  Future<void> go(PageId target) async {
    if (!hasAnyModule(AppModules.forPage(target))) return;
    if (page != target) {
      _subViewLoadVersion++;
      loadingSubView = false;
    }
    page = target;
    errorMessage = null;
    final nextRegion = _pickAllowedRegionForPage(target);
    if (nextRegion != selectedRegionId) {
      selectedRegionId = nextRegion;
      selectedMunicipalityId = null;
      destinationMunicipalityId = null;
      _invalidateSimulation();
      receivers = const [];
      await reloadAll();
      return;
    }
    if (!loadingOverview && overview == null && referenceMonth != null && target == PageId.overview) {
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
    _invalidateSimulation();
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
    await reloadAll();
  }

  Future<void> setReferenceMonth(String month) async {
    if (!availableMonths.contains(month) || month == referenceMonth) return;
    _referenceMonth = month;
    await _loadRegionalData(refreshMonths: false);
  }

  Future<void> openMunicipality(String municipalityId, {PageId target = PageId.cities}) async {
    if (!hasModule(AppModules.forPage(target), selectedRegionId)) return;
    _invalidateSimulation();
    selectedMunicipalityId = municipalityId;
    _syncDestinationWithRegion();
    page = target;
    notifyListeners();
    await _loadActivePageData();
  }

  Future<void> openSimulationForMunicipality(String originId, {String? preferredDestinationId, int? beds}) async {
    if (!hasModule(AppModules.planning, selectedRegionId)) return;
    _invalidateSimulation();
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
    _invalidateSimulation();
    selectedMunicipalityId = municipalityId;
    _syncDestinationWithRegion();
    notifyListeners();
    await _loadActivePageData();
  }

  Future<void> selectPlanningOrigin(String originId) async {
    if (originId == selectedMunicipalityId) return;
    _invalidateSimulation();
    selectedMunicipalityId = originId;
    destinationMunicipalityId = null;
    notifyListeners();
    await _loadPlanningData(keepDestination: false);
  }

  Future<void> selectPlanningDestination(String destinationId) async {
    if (destinationId == destinationMunicipalityId) return;
    _invalidateSimulation();
    destinationMunicipalityId = destinationId;
    notifyListeners();
    await runSimulation();
  }

  Future<void> setTransferBedCount(int count, {bool recalculate = true}) async {
    final safe = count < 1 ? 1 : count;
    if (safe != transferBedCount) {
      transferBedCount = safe;
      _invalidateSimulation();
      notifyListeners();
    }
    if (recalculate && simulation == null && !simulating) await runSimulation();
  }

  Future<void> _loadActivePageData() async {
    if (!isAuthenticated || loadingOverview || (referenceMonth == null && page != PageId.data)) return;
    switch (page) {
      case PageId.overview:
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

  Future<void> _loadSubView<T>(
    Future<T> Function() load,
    void Function(T) apply, {
    required String failureMessage,
  }) async {
    final request = ++_subViewLoadVersion;
    loadingSubView = true;
    notifyListeners();
    try {
      final result = await load();
      if (request == _subViewLoadVersion) apply(result);
    } on ApiException catch (e) {
      if (request == _subViewLoadVersion) errorMessage = e.message;
    } catch (_) {
      if (request == _subViewLoadVersion) errorMessage = failureMessage;
    } finally {
      if (request == _subViewLoadVersion) {
        loadingSubView = false;
        notifyListeners();
      }
    }
  }

  Future<void> _loadReceivers() async {
    receivers = const [];
    final originId = selectedMunicipality?.municipalityId;
    if (originId == null) return;
    await _loadSubView(
      () => api.getReceivers(originId, bedType: bedType, month: referenceMonth),
      (result) => receivers = result,
      failureMessage: 'Não foi possível carregar os municípios receptores.',
    );
  }

  Future<void> _loadForecast() {
    forecast = null;
    return _loadSubView(
      () => api.getMunicipalityForecast(
        selectedRegionId,
        municipalityId: selectedMunicipality?.municipalityId,
        bedType: bedType,
        month: referenceMonth,
      ),
      (result) => forecast = result,
      failureMessage: 'Não foi possível carregar a previsão de 7 dias.',
    );
  }

  Future<void> _loadMunicipalityDetail() async {
    municipalityDetail = null;
    final munId = selectedMunicipality?.municipalityId;
    if (munId == null) return;
    await _loadSubView(
      () => api.getMunicipalityDetail(munId, bedType: bedType, month: referenceMonth),
      (result) => municipalityDetail = result,
      failureMessage: 'Não foi possível carregar o diagnóstico municipal.',
    );
  }

  Future<void> _loadPlanningData({required bool keepDestination}) async {
    final request = ++_subViewLoadVersion;
    _invalidateSimulation();
    receivers = const [];
    final originId = selectedMunicipality?.municipalityId;
    if (originId == null) {
      loadingSubView = false;
      notifyListeners();
      return;
    }

    final scope = _regionalScope;
    final simulationVersion = _simulationVersion;
    bool isCurrent() => request == _subViewLoadVersion &&
        page == PageId.planning &&
        scope == _regionalScope &&
        originId == selectedMunicipality?.municipalityId;

    loadingSubView = true;
    notifyListeners();
    try {
      final candidates = await api.getReceivers(originId, bedType: scope.bedType, month: scope.referenceMonth);
      if (!isCurrent()) return;
      receivers = candidates;
      final selectedDestination = destinationMunicipalityId;
      final keepSelection = keepDestination || simulationVersion != _simulationVersion;
      final destinationIsValid = keepSelection &&
          selectedDestination != null &&
          selectedDestination != originId &&
          (receivers.any((r) => r.municipalityId == selectedDestination) ||
              municipalities.any((m) => m.municipalityId == selectedDestination));

      if (!destinationIsValid) {
        if (receivers.isNotEmpty) {
          destinationMunicipalityId = receivers.first.municipalityId;
        } else {
          _syncDestinationWithRegion(allowFallback: true);
        }
      }
    } on ApiException catch (e) {
      if (isCurrent()) errorMessage = e.message;
    } catch (_) {
      // Os municípios do recorte continuam disponíveis se a consulta de receptores falhar.
    } finally {
      if (request == _subViewLoadVersion) {
        loadingSubView = false;
        notifyListeners();
      }
    }
    if (isCurrent() && simulationVersion == _simulationVersion && canRunSimulation) {
      await runSimulation();
    }
  }

  Future<void> runSimulation() async {
    final scenario = _selectedSimulationScenario;
    _invalidateSimulation();
    if (scenario == null || !canRunSimulation || !hasModule(AppModules.planning, scenario.regionId)) {
      notifyListeners();
      return;
    }

    final version = _simulationVersion;
    bool isCurrent() => version == _simulationVersion && scenario == _selectedSimulationScenario;
    simulating = true;
    errorMessage = null;
    notifyListeners();
    try {
      final result = await api.simulateTransfer(
        originId: scenario.originId,
        destinationId: scenario.destinationId,
        bedType: scenario.bedType,
        bedCount: scenario.bedCount,
        referenceMonth: scenario.referenceMonth,
      );
      if (!isCurrent()) return;
      if (result.originId != scenario.originId ||
          result.destinationId != scenario.destinationId ||
          result.bedType != scenario.bedType ||
          result.referenceMonth != scenario.referenceMonth ||
          result.bedCount != scenario.bedCount) {
        errorMessage = 'O resultado recebido não corresponde aos parâmetros selecionados.';
        return;
      }
      _simulation = result;
      _simulatedScenario = scenario;
    } on ApiException catch (e) {
      if (isCurrent()) errorMessage = e.message;
    } catch (_) {
      if (isCurrent()) errorMessage = 'Não foi possível executar a simulação de transferência.';
    } finally {
      if (version == _simulationVersion) {
        simulating = false;
        notifyListeners();
      }
    }
  }

  Future<TransferDecisionRecord?> submitDecision(String decision, {String? note}) async {
    final scenario = _simulatedScenario;
    final result = simulation;
    if (deciding || simulating || resetting || scenario == null || result == null ||
        !hasModule(AppModules.planning, scenario.regionId)) return null;
    final permitted = switch (decision) {
      'approved' => canApproveTransfer && result.feasible,
      'rejected' => canRejectTransfer,
      _ => false,
    };
    if (!permitted) return null;

    final user = currentUser;
    deciding = true;
    errorMessage = null;
    statusMessage = null;
    notifyListeners();
    try {
      final record = await api.recordTransferDecision(
        originId: scenario.originId,
        destinationId: scenario.destinationId,
        bedType: scenario.bedType,
        bedCount: scenario.bedCount,
        decision: decision,
        referenceMonth: scenario.referenceMonth,
        note: note,
      );
      if (!identical(currentUser, user)) return record;

      _invalidateSimulation();
      statusMessage = decision == 'approved'
          ? 'Transferência aprovada (Simulado). '
              '${record.forecastMonth == null ? '' : 'Janela de ${fmtMonthLabel(record.forecastMonth!)}. '}'
              '${record.originName} (${fmtProjectedPressure(record.originRateBefore)} → ${fmtProjectedPressure(record.originRateAfter)}) e '
              '${record.destinationName} (${fmtProjectedPressure(record.destinationRateBefore)} → ${fmtProjectedPressure(record.destinationRateAfter)}).'
          : 'Sugestão recusada.';
      await reloadAll();
      return record;
    } on ApiException catch (e) {
      if (identical(currentUser, user)) errorMessage = e.message;
      return null;
    } catch (_) {
      if (identical(currentUser, user)) errorMessage = 'Não foi possível registrar a decisão do gestor.';
      return null;
    } finally {
      deciding = false;
      notifyListeners();
    }
  }

  Future<void> _loadGovernance() async {
    final scope = _regionalScope;
    await _loadSubView(
      () => api.getDataGovernance(
        month: scope.referenceMonth,
        regionId: scope.referenceMonth == null ? null : scope.regionId,
        bedType: scope.bedType,
      ),
      (result) => governance = result,
      failureMessage: 'Não foi possível carregar os metadados de governança.',
    );
    if (scope != _regionalScope || page != PageId.data || loadingOverview || !canViewDecisionHistory || governance == null) return;
    await _loadSubView(
      () => api.getTransferDecisions(regionId: scope.regionId),
      (result) => decisions = result,
      failureMessage: 'Não foi possível carregar o histórico de decisões.',
    );
  }

  Future<DemoResetResult?> resetDemo() async {
    if (!canResetDemo) return null;
    _invalidateSimulation();
    resetting = true;
    errorMessage = null;
    statusMessage = null;
    notifyListeners();
    try {
      final result = await api.resetDemo();
      statusMessage = result.message.isNotEmpty
          ? result.message
          : 'Cenário demonstrativo restaurado com sucesso.';
      await reloadAll();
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
    if (targetRegion != selectedRegionId) {
      selectedRegionId = targetRegion;
      selectedMunicipalityId = null;
      destinationMunicipalityId = null;
    }
    if (action.bedType.isNotEmpty) bedType = action.bedType;
    page = PageId.planning;
    await _loadRegionalData(suggestedAction: action);
  }
}

class AppScope extends InheritedNotifier<AppState> {
  const AppScope({super.key, required AppState state, required super.child}) : super(notifier: state);

  static AppState of(BuildContext ctx) => ctx.dependOnInheritedWidgetOfExactType<AppScope>()!.notifier!;
}
