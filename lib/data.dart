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

/// Mirrors src/Sauru.Api/Infra/PermissionsCatalog.cs (UserRoles).
class UserRoles {
  static const regionalManager = 'RegionalManager';
  static const standardUser = 'StandardUser';

  static const all = [regionalManager, standardUser];

  static String label(String? role) => switch (role?.trim()) {
        regionalManager || 'Gestor Regional' => 'Gestor Regional',
        standardUser || 'Usuário Comum' => 'Usuário Comum',
        final other when other != null && other.isNotEmpty => other,
        _ => 'Usuário Comum',
      };
}

/// Mirrors src/Sauru.Api/Infra/PermissionsCatalog.cs (AppModules).
class AppModules {
  static const int overview = 1;
  static const int map = 2;
  static const int forecasts = 3;
  static const int cities = 4;
  static const int planning = 5;
  static const int data = 6;
  static const int users = 10;

  static const List<int> allIds = [overview, map, forecasts, cities, planning, data, users];

  static int forPage(PageId page) => switch (page) {
        PageId.overview => overview,
        PageId.map => map,
        PageId.forecasts => forecasts,
        PageId.cities => cities,
        PageId.planning => planning,
        PageId.data => data,
      };

  static PageId? pageForModule(int moduleId) => switch (moduleId) {
        overview => PageId.overview,
        map => PageId.map,
        forecasts => PageId.forecasts,
        cities => PageId.cities,
        planning => PageId.planning,
        data => PageId.data,
        _ => null,
      };

  static String label(int moduleId) => switch (moduleId) {
        overview => 'Visão geral',
        map => 'Mapa de saúde',
        forecasts => 'Previsões',
        cities => 'Municípios',
        planning => 'Planejamento',
        data => 'Dados e indicadores',
        users => 'Usuários e permissões',
        _ => 'Módulo $moduleId',
      };
}

/// Mirrors src/Sauru.Api/Infra/PermissionsCatalog.cs (AppFunctions).
class AppFunctions {
  static const int runSimulation = 1;
  static const int approveTransfer = 2;
  static const int rejectTransfer = 3;
  static const int viewDecisionHistory = 4;
  static const int useAssistantAgent = 5;
  static const int resetDemo = 6;
  static const int managePermissions = 7;

  static const List<int> allIds = [
    runSimulation,
    approveTransfer,
    rejectTransfer,
    viewDecisionHistory,
    useAssistantAgent,
    resetDemo,
    managePermissions,
  ];

  static String label(int functionId) => switch (functionId) {
        runSimulation => 'Simular transferência ("E se?")',
        approveTransfer => 'Aprovar transferência preventiva',
        rejectTransfer => 'Recusar sugestão de transferência',
        viewDecisionHistory => 'Consultar histórico de decisões',
        useAssistantAgent => 'Consultar Assistente IA',
        resetDemo => 'Resetar cenário da demonstração',
        managePermissions => 'Gerenciar permissões (editar/copiar/massa)',
        _ => 'Função $functionId',
      };
}

class BedTypes {
  static const adultIcu = 'uti_adulto';
  static const clinical = 'clinico';

  static const all = [adultIcu, clinical];

  static String label(String bedType) => switch (bedType) {
        clinical => 'Clínico',
        _ => 'UTI Adulto',
      };
}

class OccupancyStatuses {
  static const normal = 'Normal';
  static const attention = 'Atenção';
  static const critical = 'Crítico';
  static const noData = 'Sem dados';
}

/// RN-04: < 75% Normal, 75%..85% Atenção, > 85% Crítico.
String classifyOccupancyStatus(double occupancyRate) {
  if (occupancyRate > 85.0) return OccupancyStatuses.critical;
  if (occupancyRate >= 75.0) return OccupancyStatuses.attention;
  return OccupancyStatuses.normal;
}

/// RN-04: < 75% #2E7D52, 75%..85% #D99B26, > 85% #D6453A.
Color occupancyStatusColor(double? occupancyRate) {
  if (occupancyRate == null) return C.muted;
  if (occupancyRate > 85.0) return C.statusCritical;
  if (occupancyRate >= 75.0) return C.statusAttention;
  return C.statusNormal;
}

Color riskColor(String status) => switch (status) {
      'Crítico' => C.statusCritical,
      'Alto' || 'Atenção' => C.statusAttention,
      OccupancyStatuses.noData => C.muted,
      _ => C.statusNormal,
    };

// ============================================================================
// JSON Parsing Helpers
// ============================================================================

double _toDouble(dynamic value, [double fallback = 0.0]) {
  if (value is num) return value.toDouble();
  if (value is String) return double.tryParse(value) ?? fallback;
  return fallback;
}

int _toInt(dynamic value, [int fallback = 0]) {
  if (value is int) return value;
  if (value is num) return value.round();
  if (value is String) return int.tryParse(value) ?? fallback;
  return fallback;
}

String _toString(dynamic value, [String fallback = '']) => value?.toString() ?? fallback;

String? _toNullableString(dynamic value) {
  final text = value?.toString();
  return (text == null || text.isEmpty) ? null : text;
}

bool _toBool(dynamic value, [bool fallback = false]) {
  if (value is bool) return value;
  if (value is String) return value.toLowerCase() == 'true';
  return fallback;
}

DateTime _toDateTime(dynamic value) {
  if (value is String && value.isNotEmpty) {
    return DateTime.tryParse(value) ?? DateTime.now().toUtc();
  }
  return DateTime.now().toUtc();
}

DateTime? _toNullableDateTime(dynamic value) {
  if (value is String && value.isNotEmpty) {
    return DateTime.tryParse(value);
  }
  return null;
}

List<T> _toList<T>(dynamic value, T Function(Map<String, dynamic>) mapper) {
  if (value is! List) return const [];
  return value.whereType<Map<String, dynamic>>().map(mapper).toList();
}

List<int> _toIntList(dynamic value) {
  if (value is! List) return const [];
  return [for (final item in value) _toInt(item)];
}

List<String> _toStringList(dynamic value) {
  if (value is! List) return const [];
  return [for (final item in value) if (item != null && item.toString().isNotEmpty) item.toString()];
}

// ============================================================================
// API DTOs (aligned with src/Sauru.Api/Contracts/ApiDtos.cs)
// ============================================================================

class UserModuleGrant {
  final String healthRegionId;
  final int moduleId;
  final String moduleCode;
  final String moduleName;
  final bool inMenu;
  final int displayOrder;

  const UserModuleGrant({
    required this.healthRegionId,
    required this.moduleId,
    required this.moduleCode,
    required this.moduleName,
    required this.inMenu,
    required this.displayOrder,
  });

  factory UserModuleGrant.fromJson(Map<String, dynamic> json) => UserModuleGrant(
        healthRegionId: _toString(json['regiao_saude_id']),
        moduleId: _toInt(json['modulo_id']),
        moduleCode: _toString(json['modulo_codigo']),
        moduleName: _toString(json['modulo_nome']),
        inMenu: _toBool(json['menu']),
        displayOrder: _toInt(json['ordem']),
      );
}

class ModulePermissionInput {
  final String healthRegionId;
  final int moduleId;

  const ModulePermissionInput({
    required this.healthRegionId,
    required this.moduleId,
  });

  factory ModulePermissionInput.fromJson(Map<String, dynamic> json) => ModulePermissionInput(
        healthRegionId: _toString(json['regiao_saude_id']),
        moduleId: _toInt(json['modulo_id']),
      );

  Map<String, dynamic> toJson() => {
        'regiao_saude_id': healthRegionId,
        'modulo_id': moduleId,
      };

  @override
  bool operator ==(Object other) =>
      other is ModulePermissionInput && other.healthRegionId == healthRegionId && other.moduleId == moduleId;

  @override
  int get hashCode => Object.hash(healthRegionId, moduleId);
}

class ModuleCatalogItem {
  final int id;
  final String code;
  final String description;
  final String groupName;
  final int displayOrder;
  final bool inMenu;

  const ModuleCatalogItem({
    required this.id,
    required this.code,
    required this.description,
    required this.groupName,
    required this.displayOrder,
    required this.inMenu,
  });

  factory ModuleCatalogItem.fromJson(Map<String, dynamic> json) => ModuleCatalogItem(
        id: _toInt(json['id']),
        code: _toString(json['codigo']),
        description: _toString(json['descricao']),
        groupName: _toString(json['grupo']),
        displayOrder: _toInt(json['ordem']),
        inMenu: _toBool(json['menu']),
      );
}

class FunctionCatalogItem {
  final int id;
  final int moduleId;
  final String code;
  final String description;
  final String detail;

  const FunctionCatalogItem({
    required this.id,
    required this.moduleId,
    required this.code,
    required this.description,
    required this.detail,
  });

  factory FunctionCatalogItem.fromJson(Map<String, dynamic> json) => FunctionCatalogItem(
        id: _toInt(json['id']),
        moduleId: _toInt(json['modulo_id']),
        code: _toString(json['codigo']),
        description: _toString(json['descricao']),
        detail: _toString(json['detalhe']),
      );
}

class HealthRegionOption {
  final String code;
  final String name;
  final String macroRegionName;

  const HealthRegionOption({
    required this.code,
    required this.name,
    required this.macroRegionName,
  });

  factory HealthRegionOption.fromJson(Map<String, dynamic> json) => HealthRegionOption(
        code: _toString(json['codigo']),
        name: _toString(json['nome']),
        macroRegionName: _toString(json['macrorregiao']),
      );
}

class PermissionsCatalog {
  final List<ModuleCatalogItem> modules;
  final List<FunctionCatalogItem> functions;
  final List<HealthRegionOption> regions;
  final List<String> managedRegionCodes;

  const PermissionsCatalog({
    required this.modules,
    required this.functions,
    required this.regions,
    required this.managedRegionCodes,
  });

  factory PermissionsCatalog.fromJson(Map<String, dynamic> json) => PermissionsCatalog(
        modules: _toList(json['modulos'], ModuleCatalogItem.fromJson),
        functions: _toList(json['funcoes'], FunctionCatalogItem.fromJson),
        regions: _toList(json['regioes'], HealthRegionOption.fromJson),
        managedRegionCodes: _toStringList(json['regioes_administradas']),
      );
}

class UserPermissions {
  final List<ModulePermissionInput> modules;
  final List<int> functions;

  const UserPermissions({
    required this.modules,
    required this.functions,
  });

  factory UserPermissions.fromJson(Map<String, dynamic> json) => UserPermissions(
        modules: _toList(json['modulos'], ModulePermissionInput.fromJson),
        functions: _toIntList(json['funcoes']),
      );

  Map<String, dynamic> toJson() => {
        'modulos': [for (final m in modules) m.toJson()],
        'funcoes': functions,
      };
}

class UserSummary {
  final int id;
  final String login;
  final String name;
  final String email;
  final String role;
  final String defaultRegionCode;
  final bool active;
  final DateTime? lastAccessAt;
  final int moduleCount;
  final int functionCount;
  final DateTime createdAt;

  const UserSummary({
    required this.id,
    required this.login,
    required this.name,
    required this.email,
    required this.role,
    required this.defaultRegionCode,
    required this.active,
    this.lastAccessAt,
    required this.moduleCount,
    required this.functionCount,
    required this.createdAt,
  });

  factory UserSummary.fromJson(Map<String, dynamic> json) => UserSummary(
        id: _toInt(json['id']),
        login: _toString(json['login']),
        name: _toString(json['nome']),
        email: _toString(json['email']),
        role: _toString(json['perfil'], UserRoles.standardUser),
        defaultRegionCode: _toString(json['regiao_padrao'], '42008'),
        active: _toBool(json['ativo'], true),
        lastAccessAt: _toNullableDateTime(json['ultimo_acesso']),
        moduleCount: _toInt(json['total_modulos']),
        functionCount: _toInt(json['total_funcoes']),
        createdAt: _toDateTime(json['criado_em']),
      );

  String get roleLabel => UserRoles.label(role);
}

class UserDetail {
  final int id;
  final String login;
  final String name;
  final String email;
  final String role;
  final String defaultRegionCode;
  final bool active;
  final DateTime? lastAccessAt;
  final DateTime createdAt;
  final List<ModulePermissionInput> modules;
  final List<int> functions;

  const UserDetail({
    required this.id,
    required this.login,
    required this.name,
    required this.email,
    required this.role,
    required this.defaultRegionCode,
    required this.active,
    this.lastAccessAt,
    required this.createdAt,
    required this.modules,
    required this.functions,
  });

  factory UserDetail.fromJson(Map<String, dynamic> json) => UserDetail(
        id: _toInt(json['id']),
        login: _toString(json['login']),
        name: _toString(json['nome']),
        email: _toString(json['email']),
        role: _toString(json['perfil'], UserRoles.standardUser),
        defaultRegionCode: _toString(json['regiao_padrao'], '42008'),
        active: _toBool(json['ativo'], true),
        lastAccessAt: _toNullableDateTime(json['ultimo_acesso']),
        createdAt: _toDateTime(json['criado_em']),
        modules: _toList(json['modulos'], ModulePermissionInput.fromJson),
        functions: _toIntList(json['funcoes']),
      );

  String get roleLabel => UserRoles.label(role);
}

class LoginResult {
  final String token;
  final DateTime expiresAt;
  final String name;
  final String email;
  final String role;
  final String? defaultRegionCode;
  final List<UserModuleGrant> permissions;
  final List<int> functions;

  const LoginResult({
    required this.token,
    required this.expiresAt,
    required this.name,
    required this.email,
    required this.role,
    this.defaultRegionCode,
    this.permissions = const [],
    this.functions = const [],
  });

  factory LoginResult.fromJson(Map<String, dynamic> json) => LoginResult(
        token: _toString(json['token'] ?? json['Token']),
        expiresAt: _toDateTime(json['expiresAt'] ?? json['ExpiresAt']),
        name: _toString(json['name'] ?? json['Name']),
        email: _toString(json['email'] ?? json['Email']),
        role: _toString(json['role'] ?? json['Role'], UserRoles.standardUser),
        defaultRegionCode: _toNullableString(json['regiao_padrao']),
        permissions: _toList(json['permissions'], UserModuleGrant.fromJson),
        functions: _toIntList(json['functions']),
      );
}

class ManagerProfile {
  final int id;
  final String login;
  final String name;
  final String email;
  final String role;
  final String? defaultRegionCode;
  final List<UserModuleGrant> permissions;
  final List<int> functions;

  const ManagerProfile({
    required this.id,
    required this.login,
    required this.name,
    required this.email,
    required this.role,
    this.defaultRegionCode,
    this.permissions = const [],
    this.functions = const [],
  });

  factory ManagerProfile.fromJson(Map<String, dynamic> json) => ManagerProfile(
        id: _toInt(json['id'] ?? json['Id']),
        login: _toString(json['login'] ?? json['Login']),
        name: _toString(json['name'] ?? json['Name']),
        email: _toString(json['email'] ?? json['Email']),
        role: _toString(json['role'] ?? json['Role'], UserRoles.standardUser),
        defaultRegionCode: _toNullableString(json['regiao_padrao']),
        permissions: _toList(json['permissions'], UserModuleGrant.fromJson),
        functions: _toIntList(json['functions']),
      );

  String get roleLabel => UserRoles.label(role);

  String get initials {
    final parts = name.trim().split(RegExp(r'\s+')).where((p) => p.isNotEmpty).toList();
    if (parts.isEmpty) return 'GR';
    if (parts.length == 1) return parts.first.substring(0, parts.first.length >= 2 ? 2 : 1).toUpperCase();
    return '${parts.first[0]}${parts.last[0]}'.toUpperCase();
  }
}

class BedOccupancyIndicator {
  final String bedType;
  final double occupancyRate;
  final int totalBeds;
  final int occupiedBeds;
  final int availableBeds;
  final String status;
  final String source;
  final bool simulated;
  final bool hasOccupancyData;

  double? get estimatedRate => hasOccupancyData ? occupancyRate : null;
  String get bedSummary => hasOccupancyData
      ? '$occupiedBeds/$totalBeds leitos · ${availableBeds == 1 ? '1 livre' : '$availableBeds livres'}'
      : '$totalBeds leitos SUS cadastrados';

  const BedOccupancyIndicator({
    required this.bedType,
    required this.occupancyRate,
    required this.totalBeds,
    required this.occupiedBeds,
    required this.availableBeds,
    required String status,
    required this.source,
    required this.simulated,
    bool? hasOccupancyData,
  })  : hasOccupancyData = hasOccupancyData ?? (totalBeds > 0),
        status = (hasOccupancyData ?? (totalBeds > 0)) ? status : OccupancyStatuses.noData;

  factory BedOccupancyIndicator.fromJson(Map<String, dynamic> json) {
    final rate = _toDouble(json['taxa_ocupacao']);
    return BedOccupancyIndicator(
      bedType: _toString(json['tipo_leito'], BedTypes.adultIcu),
      occupancyRate: rate,
      totalBeds: _toInt(json['leitos_totais']),
      occupiedBeds: _toInt(json['leitos_ocupados']),
      availableBeds: _toInt(json['leitos_disponiveis']),
      status: _toString(json['status'], classifyOccupancyStatus(rate)),
      source: _toString(json['fonte'], 'CNES + SIH/SUS'),
      simulated: _toBool(json['simulado']),
      hasOccupancyData: json['ocupacao_disponivel'] as bool?,
    );
  }
}

class HospitalSummary {
  final String cnes;
  final String name;
  final BedOccupancyIndicator currentIndicator;

  const HospitalSummary({
    required this.cnes,
    required this.name,
    required this.currentIndicator,
  });

  factory HospitalSummary.fromJson(Map<String, dynamic> json) => HospitalSummary(
        cnes: _toString(json['cnes']),
        name: _toString(json['nome']),
        currentIndicator: BedOccupancyIndicator.fromJson(
          (json['indicador_atual'] as Map<String, dynamic>?) ?? const {},
        ),
      );
}

class MunicipalitySummary {
  final String municipalityId;
  final String ibgeCode;
  final String ibge7Code;
  final String name;
  final String healthRegionId;
  final String healthRegionName;
  final String macroRegionName;
  final double latitude;
  final double longitude;
  final String? hospitalCnes;
  final String? hospitalName;
  final List<HospitalSummary> hospitals;
  final BedOccupancyIndicator currentIndicator;
  final BedOccupancyIndicator forecast7dIndicator;
  final double trendPercent;
  final int population;
  final int monthlyAdmissions;
  final String source;
  final bool simulated;

  const MunicipalitySummary({
    required this.municipalityId,
    required this.ibgeCode,
    required this.ibge7Code,
    required this.name,
    required this.healthRegionId,
    required this.healthRegionName,
    required this.macroRegionName,
    required this.latitude,
    required this.longitude,
    this.hospitalCnes,
    this.hospitalName,
    required this.hospitals,
    required this.currentIndicator,
    required this.forecast7dIndicator,
    required this.trendPercent,
    required this.population,
    required this.monthlyAdmissions,
    required this.source,
    required this.simulated,
  });

  factory MunicipalitySummary.fromJson(Map<String, dynamic> json) => MunicipalitySummary(
        municipalityId: _toString(json['municipio_id']),
        ibgeCode: _toString(json['codigo_ibge']),
        ibge7Code: _toString(json['codigo_ibge7']),
        name: _toString(json['nome']),
        healthRegionId: _toString(json['regiao_saude_id']),
        healthRegionName: _toString(json['regiao_saude_nome']),
        macroRegionName: _toString(json['macrorregiao_nome']),
        latitude: _toDouble(json['latitude']),
        longitude: _toDouble(json['longitude']),
        hospitalCnes: _toNullableString(json['hospital_cnes']),
        hospitalName: _toNullableString(json['hospital_nome']),
        hospitals: _toList(json['hospitais'], HospitalSummary.fromJson),
        currentIndicator: BedOccupancyIndicator.fromJson(
          (json['indicador_atual'] as Map<String, dynamic>?) ?? const {},
        ),
        forecast7dIndicator: BedOccupancyIndicator.fromJson(
          (json['indicador_previsto_7d'] as Map<String, dynamic>?) ?? const {},
        ),
        trendPercent: _toDouble(json['tendencia_percentual']),
        population: _toInt(json['populacao']),
        monthlyAdmissions: _toInt(json['internacoes_mes']),
        source: _toString(json['fonte'], 'CNES + SIH/SUS + IBGE'),
        simulated: _toBool(json['simulado']),
      );
}

class OverloadAlert {
  final String alertId;
  final String municipalityId;
  final String ibgeCode;
  final String municipalityName;
  final String? hospitalCnes;
  final String? hospitalName;
  final String bedType;
  final String reason;
  final BedOccupancyIndicator currentIndicator;
  final BedOccupancyIndicator forecast7dIndicator;
  final int forecastAdmissions7d;
  final DateTime calculatedAt;
  final String source;
  final bool simulated;

  const OverloadAlert({
    required this.alertId,
    required this.municipalityId,
    required this.ibgeCode,
    required this.municipalityName,
    this.hospitalCnes,
    this.hospitalName,
    required this.bedType,
    required this.reason,
    required this.currentIndicator,
    required this.forecast7dIndicator,
    required this.forecastAdmissions7d,
    required this.calculatedAt,
    required this.source,
    required this.simulated,
  });

  factory OverloadAlert.fromJson(Map<String, dynamic> json) => OverloadAlert(
        alertId: _toString(json['alerta_id']),
        municipalityId: _toString(json['municipio_id']),
        ibgeCode: _toString(json['codigo_ibge']),
        municipalityName: _toString(json['municipio_nome']),
        hospitalCnes: _toNullableString(json['hospital_cnes']),
        hospitalName: _toNullableString(json['hospital_nome']),
        bedType: _toString(json['tipo_leito'], BedTypes.adultIcu),
        reason: _toString(json['motivo']),
        currentIndicator: BedOccupancyIndicator.fromJson(
          (json['indicador_atual'] as Map<String, dynamic>?) ?? const {},
        ),
        forecast7dIndicator: BedOccupancyIndicator.fromJson(
          (json['indicador_previsto_7d'] as Map<String, dynamic>?) ?? const {},
        ),
        forecastAdmissions7d: _toInt(json['internacoes_previstas_7d']),
        calculatedAt: _toDateTime(json['calculado_em']),
        source: _toString(json['fonte'], 'CNES + SIH/SUS'),
        simulated: _toBool(json['simulado']),
      );
}

class RegionSummary {
  final String regionId;
  final String name;
  final String macroRegionName;
  final int totalMunicipalities;
  final int totalHospitalsWithBeds;

  const RegionSummary({
    required this.regionId,
    required this.name,
    required this.macroRegionName,
    required this.totalMunicipalities,
    required this.totalHospitalsWithBeds,
  });

  factory RegionSummary.fromJson(Map<String, dynamic> json) => RegionSummary(
        regionId: _toString(json['regiao_id']),
        name: _toString(json['nome']),
        macroRegionName: _toString(json['macrorregiao_nome']),
        totalMunicipalities: _toInt(json['total_municipios']),
        totalHospitalsWithBeds: _toInt(json['total_hospitais_com_leito']),
      );
}

class RegionalKpis {
  final double occupancyRate;
  final int totalBeds;
  final int occupiedBeds;
  final int availableBeds;
  final int municipalitiesAtRisk;
  final int totalMunicipalities;
  final int activeAlerts;
  final int criticalAlerts;
  final int monthlyAdmissions;
  final double occupancyDeltaPp;
  final bool hasOccupancyData;

  const RegionalKpis({
    required this.occupancyRate,
    required this.totalBeds,
    required this.occupiedBeds,
    required this.availableBeds,
    required this.municipalitiesAtRisk,
    required this.totalMunicipalities,
    required this.activeAlerts,
    required this.criticalAlerts,
    required this.monthlyAdmissions,
    required this.occupancyDeltaPp,
    bool? hasOccupancyData,
  }) : hasOccupancyData = hasOccupancyData ?? (totalBeds > 0);

  factory RegionalKpis.fromJson(Map<String, dynamic> json) => RegionalKpis(
        occupancyRate: _toDouble(json['taxa_ocupacao']),
        totalBeds: _toInt(json['leitos_totais']),
        occupiedBeds: _toInt(json['leitos_ocupados']),
        availableBeds: _toInt(json['leitos_disponiveis']),
        municipalitiesAtRisk: _toInt(json['municipios_em_risco']),
        totalMunicipalities: _toInt(json['total_municipios']),
        activeAlerts: _toInt(json['alertas_ativos']),
        criticalAlerts: _toInt(json['alertas_criticos']),
        monthlyAdmissions: _toInt(json['internacoes_mes']),
        occupancyDeltaPp: _toDouble(json['variacao_ocupacao_pp']),
        hasOccupancyData: json['ocupacao_disponivel'] as bool?,
      );
}

class CapacitySeriesPoint {
  final String month;
  final String label;
  final int admissionDemand;
  final int susBeds;
  final double occupancyRate;
  final bool hasOccupancyData;

  const CapacitySeriesPoint({
    required this.month,
    required this.label,
    required this.admissionDemand,
    required this.susBeds,
    required this.occupancyRate,
    bool? hasOccupancyData,
  }) : hasOccupancyData = hasOccupancyData ?? (susBeds > 0);

  factory CapacitySeriesPoint.fromJson(Map<String, dynamic> json) => CapacitySeriesPoint(
        month: _toString(json['mes']),
        label: _toString(json['rotulo']),
        admissionDemand: _toInt(json['demanda_internacoes']),
        susBeds: _toInt(json['leitos_sus']),
        occupancyRate: _toDouble(json['taxa_ocupacao']),
        hasOccupancyData: json['ocupacao_disponivel'] as bool?,
      );
}

class MacroTerritoryStatus {
  final String hub;
  final String macroRegion;
  final double occupancyRate;
  final String status;
  final int totalBeds;
  final int occupiedBeds;
  final String primaryRegionId;
  final bool hasOccupancyData;

  double? get estimatedRate => hasOccupancyData ? occupancyRate : null;

  const MacroTerritoryStatus({
    required this.hub,
    required this.macroRegion,
    required this.occupancyRate,
    required this.status,
    required this.totalBeds,
    required this.occupiedBeds,
    required this.primaryRegionId,
    bool? hasOccupancyData,
  }) : hasOccupancyData = hasOccupancyData ?? (totalBeds > 0);

  factory MacroTerritoryStatus.fromJson(Map<String, dynamic> json) {
    final rate = _toDouble(json['taxa_ocupacao']);
    return MacroTerritoryStatus(
      hub: _toString(json['polo']),
      macroRegion: _toString(json['macrorregiao']),
      occupancyRate: rate,
      status: _toString(json['status'], classifyOccupancyStatus(rate)),
      totalBeds: _toInt(json['leitos_totais']),
      occupiedBeds: _toInt(json['leitos_ocupados']),
      primaryRegionId: _toString(json['regiao_principal_id']),
      hasOccupancyData: json['ocupacao_disponivel'] as bool?,
    );
  }
}

class RegionalOverview {
  final RegionSummary region;
  final String bedType;
  final String referenceMonth;
  final DateTime updatedAt;
  final RegionalKpis kpis;
  final List<OverloadAlert> alerts;
  final List<MunicipalitySummary> municipalities;
  final List<CapacitySeriesPoint> capacitySeries;
  final List<MacroTerritoryStatus> territoryMap;
  final String source;
  final bool simulated;

  const RegionalOverview({
    required this.region,
    required this.bedType,
    required this.referenceMonth,
    required this.updatedAt,
    required this.kpis,
    required this.alerts,
    required this.municipalities,
    required this.capacitySeries,
    required this.territoryMap,
    required this.source,
    required this.simulated,
  });

  factory RegionalOverview.fromJson(Map<String, dynamic> json) => RegionalOverview(
        region: RegionSummary.fromJson((json['regiao'] as Map<String, dynamic>?) ?? const {}),
        bedType: _toString(json['tipo_leito'], BedTypes.adultIcu),
        referenceMonth: _toString(json['mes_referencia'], '2026-06'),
        updatedAt: _toDateTime(json['atualizado_em']),
        kpis: RegionalKpis.fromJson((json['kpis'] as Map<String, dynamic>?) ?? const {}),
        alerts: _toList(json['alertas'], OverloadAlert.fromJson),
        municipalities: _toList(json['municipios'], MunicipalitySummary.fromJson),
        capacitySeries: _toList(json['serie_capacidade'], CapacitySeriesPoint.fromJson),
        territoryMap: _toList(json['mapa_territorios'], MacroTerritoryStatus.fromJson),
        source: _toString(json['fonte'], 'CNES + SIH/SUS + IBGE'),
        simulated: _toBool(json['simulado']),
      );
}

class ForecastPoint {
  final String label;
  final double value;
  final double min;
  final double max;
  final bool projected;

  const ForecastPoint({
    required this.label,
    required this.value,
    required this.min,
    required this.max,
    required this.projected,
  });

  factory ForecastPoint.fromJson(Map<String, dynamic> json) => ForecastPoint(
        label: _toString(json['rotulo']),
        value: _toDouble(json['valor']),
        min: _toDouble(json['minimo']),
        max: _toDouble(json['maximo']),
        projected: _toBool(json['projetado']),
      );
}

class BedDayForecast {
  final DateTime windowStart;
  final DateTime windowEnd;
  final String granularity;
  final String capacityReferenceMonth;
  final int referenceBeds;
  final int demandBedDays;
  final int capacityBedDays;
  final int marginBedDays;
  final int deficitBedDays;
  final double pressurePercent;
  final String status;
  final int seasonalMonths;

  int get windowDays => windowEnd.difference(windowStart).inDays + 1;

  const BedDayForecast({
    required this.windowStart,
    required this.windowEnd,
    required this.granularity,
    required this.capacityReferenceMonth,
    required this.referenceBeds,
    required this.demandBedDays,
    required this.capacityBedDays,
    required this.marginBedDays,
    required this.deficitBedDays,
    required this.pressurePercent,
    required this.status,
    required this.seasonalMonths,
  });

  factory BedDayForecast.fromJson(Map<String, dynamic> json) => BedDayForecast(
        windowStart: DateTime.parse("${json['inicio_janela']}T00:00:00Z"),
        windowEnd: DateTime.parse("${json['fim_janela']}T00:00:00Z"),
        granularity: _toString(json['granularidade']),
        capacityReferenceMonth: _toString(json['competencia_capacidade']),
        referenceBeds: _toInt(json['leitos_sus_referencia']),
        demandBedDays: _toInt(json['demanda_leitos_dia']),
        capacityBedDays: _toInt(json['capacidade_leitos_dia']),
        marginBedDays: _toInt(json['margem_leitos_dia']),
        deficitBedDays: _toInt(json['deficit_leitos_dia']),
        pressurePercent: _toDouble(json['pressao_percentual']),
        status: _toString(json['status']),
        seasonalMonths: _toInt(json['competencias_sazonais']),
      );
}

class MunicipalityForecast {
  final String municipalityId;
  final String municipalityName;
  final String? hospitalCnes;
  final String? hospitalName;
  final String healthRegionId;
  final String healthRegionName;
  final String bedType;
  final String referenceMonth;
  final DateTime calculatedAt;
  final int currentMonthAdmissions;
  final int forecastAdmissions7d;
  final double trendPercent;
  final BedOccupancyIndicator currentIndicator;
  final BedOccupancyIndicator forecast7dIndicator;
  final List<ForecastPoint> observedSeries;
  final List<ForecastPoint> projectedSeries;
  final bool exceedsCriticalLimit;
  final String earlyWarningMessage;
  final String operationalOpportunityMessage;
  final BedDayForecast? bedDayForecast;
  final String source;
  final bool simulated;

  const MunicipalityForecast({
    required this.municipalityId,
    required this.municipalityName,
    this.hospitalCnes,
    this.hospitalName,
    required this.healthRegionId,
    required this.healthRegionName,
    required this.bedType,
    required this.referenceMonth,
    required this.calculatedAt,
    required this.currentMonthAdmissions,
    required this.forecastAdmissions7d,
    required this.trendPercent,
    required this.currentIndicator,
    required this.forecast7dIndicator,
    required this.observedSeries,
    required this.projectedSeries,
    required this.exceedsCriticalLimit,
    required this.earlyWarningMessage,
    required this.operationalOpportunityMessage,
    this.bedDayForecast,
    required this.source,
    required this.simulated,
  });

  factory MunicipalityForecast.fromJson(Map<String, dynamic> json) => MunicipalityForecast(
        municipalityId: _toString(json['municipio_id']),
        municipalityName: _toString(json['municipio_nome']),
        hospitalCnes: _toNullableString(json['hospital_cnes']),
        hospitalName: _toNullableString(json['hospital_nome']),
        healthRegionId: _toString(json['regiao_saude_id']),
        healthRegionName: _toString(json['regiao_saude_nome']),
        bedType: _toString(json['tipo_leito'], BedTypes.adultIcu),
        referenceMonth: _toString(json['mes_referencia'], '2026-06'),
        calculatedAt: _toDateTime(json['calculado_em']),
        currentMonthAdmissions: _toInt(json['internacoes_mes_atual']),
        forecastAdmissions7d: _toInt(json['internacoes_previstas_7d']),
        trendPercent: _toDouble(json['tendencia_percentual']),
        currentIndicator: BedOccupancyIndicator.fromJson(
          (json['indicador_atual'] as Map<String, dynamic>?) ?? const {},
        ),
        forecast7dIndicator: BedOccupancyIndicator.fromJson(
          (json['indicador_previsto_7d'] as Map<String, dynamic>?) ?? const {},
        ),
        observedSeries: _toList(json['serie_observada'], ForecastPoint.fromJson),
        projectedSeries: _toList(json['serie_projetada'], ForecastPoint.fromJson),
        exceedsCriticalLimit: _toBool(json['ultrapassa_limite_critico']),
        earlyWarningMessage: _toString(json['alerta_sinal']),
        operationalOpportunityMessage: _toString(json['oportunidade_operacional']),
        bedDayForecast: switch (json['demanda_capacidade']) {
          Map<String, dynamic> projection => BedDayForecast.fromJson(projection),
          _ => null,
        },
        source: _toString(json['fonte'], 'SIH/SUS + CNES'),
        simulated: _toBool(json['simulado'], true),
      );
}

class DemandCompositionItem {
  final String chapter;
  final String description;
  final int admissions;
  final double sharePercent;

  const DemandCompositionItem({
    required this.chapter,
    required this.description,
    required this.admissions,
    required this.sharePercent,
  });

  factory DemandCompositionItem.fromJson(Map<String, dynamic> json) => DemandCompositionItem(
        chapter: _toString(json['capitulo']),
        description: _toString(json['descricao']),
        admissions: _toInt(json['internacoes']),
        sharePercent: _toDouble(json['participacao_percentual']),
      );
}

class MunicipalityDetail {
  final MunicipalitySummary municipality;
  final BedOccupancyIndicator adultIcuIndicator;
  final BedOccupancyIndicator clinicalIndicator;
  final List<DemandCompositionItem> demandComposition;
  final int inboundFlowMonth;
  final int outboundFlowMonth;
  final int forecastAdmissions7d;
  final DateTime calculatedAt;
  final String source;
  final bool simulated;

  const MunicipalityDetail({
    required this.municipality,
    required this.adultIcuIndicator,
    required this.clinicalIndicator,
    required this.demandComposition,
    required this.inboundFlowMonth,
    required this.outboundFlowMonth,
    required this.forecastAdmissions7d,
    required this.calculatedAt,
    required this.source,
    required this.simulated,
  });

  factory MunicipalityDetail.fromJson(Map<String, dynamic> json) => MunicipalityDetail(
        municipality: MunicipalitySummary.fromJson((json['municipio'] as Map<String, dynamic>?) ?? const {}),
        adultIcuIndicator: BedOccupancyIndicator.fromJson(
          (json['indicador_uti_adulto'] as Map<String, dynamic>?) ?? const {},
        ),
        clinicalIndicator: BedOccupancyIndicator.fromJson(
          (json['indicador_clinico'] as Map<String, dynamic>?) ?? const {},
        ),
        demandComposition: _toList(json['composicao_demanda'], DemandCompositionItem.fromJson),
        inboundFlowMonth: _toInt(json['fluxo_recebido_mes']),
        outboundFlowMonth: _toInt(json['fluxo_enviado_mes']),
        forecastAdmissions7d: _toInt(json['internacoes_previstas_7d']),
        calculatedAt: _toDateTime(json['calculado_em']),
        source: _toString(json['fonte'], 'CNES + SIH/SUS + IBGE'),
        simulated: _toBool(json['simulado']),
      );
}

class ReceiverMunicipality {
  final String municipalityId;
  final String ibgeCode;
  final String municipalityName;
  final String? hospitalCnes;
  final String? hospitalName;
  final double distanceKm;
  final int historicalMonthlyFlow;
  final BedOccupancyIndicator currentIndicator;
  final int safeReceptionCapacity;
  final String source;
  final bool simulated;
  final BedDayForecast? projectedDemand;
  final bool? hasFlowHistory;
  final String? rankingReason;

  double? get pressurePercent => projectedDemand?.pressurePercent ?? currentIndicator.estimatedRate;
  String get pressureStatus => projectedDemand?.status ?? currentIndicator.status;
  String get flowLabel => (hasFlowHistory ?? (historicalMonthlyFlow > 0))
      ? '${fmtInt(historicalMonthlyFlow)} internações/mês em média'
      : 'Sem histórico de fluxo';

  const ReceiverMunicipality({
    required this.municipalityId,
    required this.ibgeCode,
    required this.municipalityName,
    this.hospitalCnes,
    this.hospitalName,
    required this.distanceKm,
    required this.historicalMonthlyFlow,
    required this.currentIndicator,
    required this.safeReceptionCapacity,
    required this.source,
    required this.simulated,
    this.projectedDemand,
    this.hasFlowHistory,
    this.rankingReason,
  });

  factory ReceiverMunicipality.fromJson(Map<String, dynamic> json) => ReceiverMunicipality(
        municipalityId: _toString(json['municipio_id']),
        ibgeCode: _toString(json['codigo_ibge']),
        municipalityName: _toString(json['municipio_nome']),
        hospitalCnes: _toNullableString(json['hospital_cnes']),
        hospitalName: _toNullableString(json['hospital_nome']),
        distanceKm: _toDouble(json['distancia_km']),
        historicalMonthlyFlow: _toInt(json['fluxo_historico_mensal']),
        currentIndicator: BedOccupancyIndicator.fromJson(
          (json['indicador_atual'] as Map<String, dynamic>?) ?? const {},
        ),
        safeReceptionCapacity: _toInt(json['capacidade_recepcao_segura']),
        source: _toString(json['fonte'], 'CNES + SIH/SUS + IBGE'),
        simulated: _toBool(json['simulado']),
        projectedDemand: switch (json['demanda_projetada']) {
          Map<String, dynamic> projection => BedDayForecast.fromJson(projection),
          _ => null,
        },
        hasFlowHistory: json['historico_fluxo_disponivel'] as bool?,
        rankingReason: _toNullableString(json['justificativa_ranking']),
      );
}

class TransferWindow {
  final int transferredBedDays;
  final BedDayForecast originBefore;
  final BedDayForecast originAfter;
  final BedDayForecast destinationBefore;
  final BedDayForecast destinationAfter;
  final bool originLeavesCritical;
  final bool destinationBelowLimit;

  const TransferWindow({
    required this.transferredBedDays,
    required this.originBefore,
    required this.originAfter,
    required this.destinationBefore,
    required this.destinationAfter,
    required this.originLeavesCritical,
    required this.destinationBelowLimit,
  });

  factory TransferWindow.fromJson(Map<String, dynamic> json) => TransferWindow(
        transferredBedDays: _toInt(json['leitos_dia_remanejados']),
        originBefore: BedDayForecast.fromJson(json['origem_antes'] as Map<String, dynamic>),
        originAfter: BedDayForecast.fromJson(json['origem_depois'] as Map<String, dynamic>),
        destinationBefore: BedDayForecast.fromJson(json['destino_antes'] as Map<String, dynamic>),
        destinationAfter: BedDayForecast.fromJson(json['destino_depois'] as Map<String, dynamic>),
        originLeavesCritical: _toBool(json['origem_sai_da_faixa_critica']),
        destinationBelowLimit: _toBool(json['destino_abaixo_do_limite']),
      );
}

class TransferSimulation {
  final bool feasible;
  final String? blockReason;
  final String originId;
  final String originName;
  final String destinationId;
  final String destinationName;
  final String bedType;
  final String referenceMonth;
  final int bedCount;
  final double distanceKm;
  final BedOccupancyIndicator originBefore;
  final BedOccupancyIndicator originAfter;
  final BedOccupancyIndicator destinationBefore;
  final BedOccupancyIndicator destinationAfter;
  final String rationale;
  final String source;
  final bool simulated;
  final TransferWindow? projectedWindow;

  double? get originPressureBefore => projectedWindow?.originBefore.pressurePercent ?? originBefore.estimatedRate;
  double? get originPressureAfter => projectedWindow?.originAfter.pressurePercent ?? originAfter.estimatedRate;
  double? get destinationPressureBefore => projectedWindow?.destinationBefore.pressurePercent ?? destinationBefore.estimatedRate;
  double? get destinationPressureAfter => projectedWindow?.destinationAfter.pressurePercent ?? destinationAfter.estimatedRate;

  const TransferSimulation({
    required this.feasible,
    this.blockReason,
    required this.originId,
    required this.originName,
    required this.destinationId,
    required this.destinationName,
    required this.bedType,
    required this.referenceMonth,
    required this.bedCount,
    required this.distanceKm,
    required this.originBefore,
    required this.originAfter,
    required this.destinationBefore,
    required this.destinationAfter,
    required this.rationale,
    required this.source,
    required this.simulated,
    this.projectedWindow,
  });

  factory TransferSimulation.fromJson(Map<String, dynamic> json) => TransferSimulation(
        feasible: _toBool(json['viavel']),
        blockReason: _toNullableString(json['motivo_bloqueio']),
        originId: _toString(json['origem_id']),
        originName: _toString(json['origem_nome']),
        destinationId: _toString(json['destino_id']),
        destinationName: _toString(json['destino_nome']),
        bedType: _toString(json['tipo_leito'], BedTypes.adultIcu),
        referenceMonth: _toString(json['mes_referencia'], '2026-06'),
        bedCount: _toInt(json['qtd_leitos']),
        distanceKm: _toDouble(json['distancia_km']),
        originBefore: BedOccupancyIndicator.fromJson((json['origem_antes'] as Map<String, dynamic>?) ?? const {}),
        originAfter: BedOccupancyIndicator.fromJson((json['origem_depois'] as Map<String, dynamic>?) ?? const {}),
        destinationBefore: BedOccupancyIndicator.fromJson((json['destino_antes'] as Map<String, dynamic>?) ?? const {}),
        destinationAfter: BedOccupancyIndicator.fromJson((json['destino_depois'] as Map<String, dynamic>?) ?? const {}),
        rationale: _toString(json['justificativa']),
        source: _toString(json['fonte'], 'Simulação SAURU (CNES + SIH/SUS)'),
        simulated: _toBool(json['simulado'], true),
        projectedWindow: switch (json['janela_projetada']) {
          Map<String, dynamic> window => TransferWindow.fromJson(window),
          _ => null,
        },
      );
}

class TransferDecisionRecord {
  final int id;
  final String healthRegionId;
  final String referenceMonth;
  final String bedType;
  final String originId;
  final String originName;
  final String? originCnes;
  final String destinationId;
  final String destinationName;
  final String? destinationCnes;
  final int bedCount;
  final String status;
  final double originRateBefore;
  final double originRateAfter;
  final double destinationRateBefore;
  final double destinationRateAfter;
  final double distanceKm;
  final DateTime decidedAt;
  final String? note;
  final bool simulated;
  final String? forecastMonth;

  const TransferDecisionRecord({
    required this.id,
    required this.healthRegionId,
    required this.referenceMonth,
    required this.bedType,
    required this.originId,
    required this.originName,
    this.originCnes,
    required this.destinationId,
    required this.destinationName,
    this.destinationCnes,
    required this.bedCount,
    required this.status,
    required this.originRateBefore,
    required this.originRateAfter,
    required this.destinationRateBefore,
    required this.destinationRateAfter,
    required this.distanceKm,
    required this.decidedAt,
    this.note,
    required this.simulated,
    this.forecastMonth,
  });

  factory TransferDecisionRecord.fromJson(Map<String, dynamic> json) => TransferDecisionRecord(
        id: _toInt(json['id']),
        healthRegionId: _toString(json['regiao_saude_id']),
        referenceMonth: _toString(json['mes_referencia']),
        bedType: _toString(json['tipo_leito'], BedTypes.adultIcu),
        originId: _toString(json['origem_id']),
        originName: _toString(json['origem_nome']),
        originCnes: _toNullableString(json['origem_cnes']),
        destinationId: _toString(json['destino_id']),
        destinationName: _toString(json['destino_nome']),
        destinationCnes: _toNullableString(json['destino_cnes']),
        bedCount: _toInt(json['qtd_leitos']),
        status: _toString(json['status']),
        originRateBefore: _toDouble(json['taxa_origem_antes']),
        originRateAfter: _toDouble(json['taxa_origem_depois']),
        destinationRateBefore: _toDouble(json['taxa_destino_antes']),
        destinationRateAfter: _toDouble(json['taxa_destino_depois']),
        distanceKm: _toDouble(json['distancia_km']),
        decidedAt: _toDateTime(json['decidido_em']),
        note: _toNullableString(json['observacao']),
        simulated: _toBool(json['simulado'], true),
        forecastMonth: _toNullableString(json['mes_projetado']),
      );
}

class DemoResetResult {
  final bool reset;
  final int removedDecisions;
  final String message;

  const DemoResetResult({
    required this.reset,
    required this.removedDecisions,
    required this.message,
  });

  factory DemoResetResult.fromJson(Map<String, dynamic> json) => DemoResetResult(
        reset: _toBool(json['reset']),
        removedDecisions: _toInt(json['decisoes_removidas']),
        message: _toString(json['mensagem']),
      );
}

class DataSourceItem {
  final String source;
  final String dataset;
  final String period;
  final String completeness;
  final String kind;
  final String status;
  final int recordCount;
  final String? sourceReference;

  const DataSourceItem({
    required this.source,
    required this.dataset,
    required this.period,
    required this.completeness,
    required this.kind,
    required this.status,
    required this.recordCount,
    this.sourceReference,
  });

  factory DataSourceItem.fromJson(Map<String, dynamic> json) => DataSourceItem(
        source: _toString(json['fonte']),
        dataset: _toString(json['conjunto']),
        period: _toString(json['periodo']),
        completeness: _toString(json['completude']),
        kind: _toString(json['tipo']),
        status: _toString(json['status']),
        recordCount: _toInt(json['registros']),
        sourceReference: _toNullableString(json['referencia_fonte']),
      );
}

class RegionalDataCoverage {
  final String regionId;
  final String referenceMonth;
  final String bedType;
  final int registeredMunicipalities;
  final int municipalitiesWithBedsAndAdmissions;
  final bool hasRegionalFlow;
  final bool meetsMinimumCoverage;

  const RegionalDataCoverage({
    required this.regionId,
    required this.referenceMonth,
    required this.bedType,
    required this.registeredMunicipalities,
    required this.municipalitiesWithBedsAndAdmissions,
    required this.hasRegionalFlow,
    required this.meetsMinimumCoverage,
  });

  factory RegionalDataCoverage.fromJson(Map<String, dynamic> json) => RegionalDataCoverage(
        regionId: _toString(json['regiao_id']),
        referenceMonth: _toString(json['mes_referencia']),
        bedType: _toString(json['tipo_leito']),
        registeredMunicipalities: _toInt(json['municipios_cadastrados']),
        municipalitiesWithBedsAndAdmissions: _toInt(json['municipios_com_leitos_e_internacoes']),
        hasRegionalFlow: _toBool(json['tem_fluxo_regional']),
        meetsMinimumCoverage: _toBool(json['cobertura_minima']),
      );
}

class DataGovernance {
  final List<DataSourceItem> sources;
  final int totalLoadedRecords;
  final DateTime? lastLoadedAt;
  final String referenceMonth;
  final List<TransferDecisionRecord> recentDecisions;
  final String transparencyNotice;
  final RegionalDataCoverage? coverage;

  const DataGovernance({
    required this.sources,
    required this.totalLoadedRecords,
    this.lastLoadedAt,
    required this.referenceMonth,
    required this.recentDecisions,
    required this.transparencyNotice,
    this.coverage,
  });

  factory DataGovernance.fromJson(Map<String, dynamic> json) {
    final coverage = json['cobertura_recorte'];
    return DataGovernance(
      sources: _toList(json['fontes'], DataSourceItem.fromJson),
      totalLoadedRecords: _toInt(json['total_registros_carregados']),
      lastLoadedAt: _toNullableDateTime(json['ultima_carga']),
      referenceMonth: _toString(json['competencia_referencia'], '2026-06'),
      recentDecisions: _toList(json['decisoes_recentes'], TransferDecisionRecord.fromJson),
      transparencyNotice: _toString(json['aviso_transparencia']),
      coverage: coverage is Map<String, dynamic> ? RegionalDataCoverage.fromJson(coverage) : null,
    );
  }
}

class AgentStatus {
  final String mode;
  final bool llmConfigured;

  const AgentStatus({
    required this.mode,
    required this.llmConfigured,
  });

  factory AgentStatus.fromJson(Map<String, dynamic> json) => AgentStatus(
        mode: _toString(json['mode'], 'local_fallback'),
        llmConfigured: _toBool(json['llm_configured']),
      );

  bool get isLocalFallback => mode != 'llm' && mode != 'live';
}

class AgentSuggestedRegion {
  final String regionId;
  final String name;

  const AgentSuggestedRegion({
    required this.regionId,
    required this.name,
  });

  factory AgentSuggestedRegion.fromJson(Map<String, dynamic> json) => AgentSuggestedRegion(
        regionId: _toString(json['regiao_id']),
        name: _toString(json['nome']),
      );
}

class AgentConversationContext {
  final String? lastIntent;
  final String? lastRegionId;
  final String? lastOriginId;
  final String? lastDestinationId;
  final String? lastBedType;
  final int? lastBedCount;
  final String? lastReferenceMonth;
  final List<String> lastReceiverIds;
  final int? lastForecastHorizonDays;

  const AgentConversationContext({
    this.lastIntent,
    this.lastRegionId,
    this.lastOriginId,
    this.lastDestinationId,
    this.lastBedType,
    this.lastBedCount,
    this.lastReferenceMonth,
    this.lastReceiverIds = const [],
    this.lastForecastHorizonDays,
  });

  factory AgentConversationContext.fromJson(Map<String, dynamic> json) => AgentConversationContext(
        lastIntent: _toNullableString(json['ultima_intencao']),
        lastRegionId: _toNullableString(json['ultima_regiao_id']),
        lastOriginId: _toNullableString(json['ultima_origem_id']),
        lastDestinationId: _toNullableString(json['ultimo_destino_id']),
        lastBedType: _toNullableString(json['ultimo_tipo_leito']),
        lastBedCount: json['ultima_qtd_leitos'] is num ? (json['ultima_qtd_leitos'] as num).toInt() : null,
        lastReferenceMonth: _toNullableString(json['ultimo_mes_referencia']),
        lastReceiverIds: (json['ultimos_receptores_ids'] as List<dynamic>? ?? const [])
            .map((e) => e.toString())
            .where((e) => e.isNotEmpty)
            .toList(),
        lastForecastHorizonDays: json['ultimo_horizonte_dias'] is num ? (json['ultimo_horizonte_dias'] as num).toInt() : null,
      );

  Map<String, dynamic> toJson() => {
        if (lastIntent != null) 'ultima_intencao': lastIntent,
        if (lastRegionId != null) 'ultima_regiao_id': lastRegionId,
        if (lastOriginId != null) 'ultima_origem_id': lastOriginId,
        if (lastDestinationId != null) 'ultimo_destino_id': lastDestinationId,
        if (lastBedType != null) 'ultimo_tipo_leito': lastBedType,
        if (lastBedCount != null) 'ultima_qtd_leitos': lastBedCount,
        if (lastReferenceMonth != null) 'ultimo_mes_referencia': lastReferenceMonth,
        if (lastReceiverIds.isNotEmpty) 'ultimos_receptores_ids': lastReceiverIds,
        if (lastForecastHorizonDays != null) 'ultimo_horizonte_dias': lastForecastHorizonDays,
      };
}

class AgentSuggestedAction {
  final String originId;
  final String originName;
  final String destinationId;
  final String destinationName;
  final String bedType;
  final int bedCount;
  final String referenceMonth;
  final String? regionId;

  const AgentSuggestedAction({
    required this.originId,
    required this.originName,
    required this.destinationId,
    required this.destinationName,
    required this.bedType,
    required this.bedCount,
    required this.referenceMonth,
    this.regionId,
  });

  factory AgentSuggestedAction.fromJson(Map<String, dynamic> json) => AgentSuggestedAction(
        originId: _toString(json['origem_id']),
        originName: _toString(json['origem_nome']),
        destinationId: _toString(json['destino_id']),
        destinationName: _toString(json['destino_nome']),
        bedType: _toString(json['tipo_leito'], BedTypes.adultIcu),
        bedCount: _toInt(json['qtd_leitos']),
        referenceMonth: _toString(json['mes_referencia'], '2026-06'),
        regionId: _toNullableString(json['regiao_id']),
      );
}

class AgentToolTrace {
  final String tool;
  final String argumentsJson;
  final String summary;

  const AgentToolTrace({
    required this.tool,
    required this.argumentsJson,
    required this.summary,
  });

  factory AgentToolTrace.fromJson(Map<String, dynamic> json) => AgentToolTrace(
        tool: _toString(json['tool']),
        argumentsJson: _toString(json['arguments_json']),
        summary: _toString(json['summary']),
      );
}

class AgentChatResult {
  final String reply;
  final String mode;
  final List<AgentToolTrace> toolsExecuted;
  final AgentSuggestedAction? suggestedAction;
  final bool guardrailApplied;
  final List<String> followUpSuggestions;
  final AgentSuggestedRegion? suggestedRegionSwitch;
  final AgentConversationContext? conversationContext;

  const AgentChatResult({
    required this.reply,
    required this.mode,
    required this.toolsExecuted,
    this.suggestedAction,
    required this.guardrailApplied,
    this.followUpSuggestions = const [],
    this.suggestedRegionSwitch,
    this.conversationContext,
  });

  factory AgentChatResult.fromJson(Map<String, dynamic> json) => AgentChatResult(
        reply: _toString(json['reply']),
        mode: _toString(json['mode'], 'local_fallback'),
        toolsExecuted: _toList(json['tools_executed'], AgentToolTrace.fromJson),
        suggestedAction: json['suggested_action'] is Map<String, dynamic>
            ? AgentSuggestedAction.fromJson(json['suggested_action'] as Map<String, dynamic>)
            : null,
        guardrailApplied: _toBool(json['guardrail_applied']),
        followUpSuggestions: (json['sugestoes_proximas'] as List<dynamic>? ?? const [])
            .map((e) => e.toString())
            .where((e) => e.trim().isNotEmpty)
            .toList(),
        suggestedRegionSwitch: json['troca_ambiente_sugerida'] is Map<String, dynamic>
            ? AgentSuggestedRegion.fromJson(json['troca_ambiente_sugerida'] as Map<String, dynamic>)
            : null,
        conversationContext: json['contexto_conversa'] is Map<String, dynamic>
            ? AgentConversationContext.fromJson(json['contexto_conversa'] as Map<String, dynamic>)
            : null,
      );

  bool get isLiveLlm => mode == 'llm' || mode == 'live';
}

// ============================================================================
// PT-BR Formatting Helpers
// ============================================================================

String fmtInt(int v) {
  final negative = v < 0;
  final s = v.abs().toString();
  final b = StringBuffer();
  for (var i = 0; i < s.length; i++) {
    if (i > 0 && (s.length - i) % 3 == 0) b.write('.');
    b.write(s[i]);
  }
  return negative ? '-$b' : b.toString();
}

String fmtDecimal(double v, [int digits = 1]) => v.toStringAsFixed(digits).replaceAll('.', ',');

String fmtPercent(double v) => '${fmtDecimal(v)}%';

String fmtOccupancy(double? rate) => rate == null ? OccupancyStatuses.noData : fmtPercent(rate);

String fmtProjectedPressure(double? rate) {
  if (rate == null) return OccupancyStatuses.noData;

  final label = fmtPercent(rate);
  if (label == '85,0%' && rate != 85) return rate < 85 ? '< 85,0%' : '> 85,0%';
  if (label == '100,0%' && rate > 100) return '> 100,0%';
  return label;
}

String fmtKm(double v) => '${fmtDecimal(v)} km';

String fmtSignedPercent(double v) => '${v >= 0 ? '+' : ''}${fmtDecimal(v)}%';

String fmtDeltaPp(double v) => '${v >= 0 ? '+' : ''}${fmtDecimal(v)} p.p.';

String fmtDatePtBr(DateTime date) {
  final dd = date.day.toString().padLeft(2, '0');
  final mm = date.month.toString().padLeft(2, '0');
  return '$dd/$mm/${date.year}';
}

String fmtDateTimePtBr(DateTime dt) {
  final local = dt.toLocal();
  final hh = local.hour.toString().padLeft(2, '0');
  final mi = local.minute.toString().padLeft(2, '0');
  return '${fmtDatePtBr(local)} $hh:$mi';
}

String fmtMonthLabel(String yyyyMm) {
  const names = ['Jan', 'Fev', 'Mar', 'Abr', 'Mai', 'Jun', 'Jul', 'Ago', 'Set', 'Out', 'Nov', 'Dez'];
  final parts = yyyyMm.split('-');
  if (parts.length != 2) return yyyyMm;
  final m = int.tryParse(parts[1]);
  if (m == null || m < 1 || m > 12) return yyyyMm;
  return '${names[m - 1]}/${parts[0]}';
}
