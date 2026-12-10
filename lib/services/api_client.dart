import 'dart:convert';
import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;
import '../data.dart';

class ApiException implements Exception {
  final int statusCode;
  final String message;

  const ApiException(this.statusCode, this.message);

  @override
  String toString() => message;
}

abstract class SauruApiClient {
  String? get token;
  set token(String? value);
  VoidCallback? onUnauthorized;

  Future<LoginResult> login(String login, String password);
  Future<void> logout();
  Future<ManagerProfile> getMe();
  Future<List<RegionSummary>> getRegions({String? bedType, String? month});
  Future<List<String>> getAvailableMonths(String regionCode, {required String bedType});
  Future<RegionalOverview> getRegionalOverview(String regionCode, {String? bedType, String? month});
  Future<MunicipalityForecast> getMunicipalityForecast(
    String regionCode, {
    String? municipalityId,
    String? bedType,
    String? month,
  });
  Future<MunicipalityDetail> getMunicipalityDetail(String ibge6, {String? bedType, String? month});
  Future<List<ReceiverMunicipality>> getReceivers(String ibge6, {String? bedType, String? month});
  Future<TransferSimulation> simulateTransfer({
    required String originId,
    required String destinationId,
    required String bedType,
    required int bedCount,
    String? referenceMonth,
  });
  Future<TransferDecisionRecord> recordTransferDecision({
    required String originId,
    required String destinationId,
    required String bedType,
    required int bedCount,
    required String decision,
    String? referenceMonth,
    String? note,
  });
  Future<List<TransferDecisionRecord>> getTransferDecisions({String? regionId});
  Future<DemoResetResult> resetDemo();
  Future<DataGovernance> getDataGovernance({String? month, String? regionId, String? bedType});
  Future<AgentStatus> getAgentStatus();
  Future<AgentChatResult> sendAgentMessage({
    required String message,
    String? regionId,
    String? referenceMonth,
    String? bedType,
    String? originMunicipalityId,
    AgentConversationContext? conversationContext,
  });

  // Users & Granular Permissions
  Future<List<UserSummary>> listUsers();
  Future<UserDetail> getUserDetail(int userId);
  Future<UserDetail> createUser({
    required String name,
    required String login,
    required String email,
    required String role,
    required String password,
    String? defaultRegionCode,
    List<ModulePermissionInput>? modules,
    List<int>? functions,
  });
  Future<void> updateUser(
    int userId, {
    required String name,
    required String login,
    required String email,
    required String role,
    String? defaultRegionCode,
    String? password,
    List<ModulePermissionInput>? modules,
    List<int>? functions,
  });
  Future<void> updateUserStatus(int userId, bool active);
  Future<PermissionsCatalog> getPermissionsCatalog();
  Future<UserPermissions> getUserPermissions(int userId);
  Future<void> saveUserPermissions(int userId, UserPermissions permissions);
  Future<void> copyPermissions({
    required int sourceUserId,
    required List<int> targetUserIds,
    bool merge = false,
  });
  Future<void> applyBulkPermissions({
    required List<int> userIds,
    required List<int> moduleIds,
    required List<String> healthRegionCodes,
    required List<int> functionIds,
    required bool grant,
  });
}

class HttpSauruApiClient implements SauruApiClient {
  static const defaultBaseUrl = String.fromEnvironment('API_BASE_URL', defaultValue: '/api');

  final String baseUrl;
  final http.Client httpClient;

  @override
  String? token;

  @override
  VoidCallback? onUnauthorized;

  HttpSauruApiClient({
    this.baseUrl = defaultBaseUrl,
    http.Client? httpClient,
  }) : httpClient = httpClient ?? http.Client();

  Uri _buildUri(String path, [Map<String, String?>? query]) {
    final normalizedBase = baseUrl.endsWith('/') ? baseUrl.substring(0, baseUrl.length - 1) : baseUrl;
    final normalizedPath = path.startsWith('/') ? path : '/$path';
    final filtered = <String, String>{};
    if (query != null) {
      for (final entry in query.entries) {
        if (entry.value != null && entry.value!.isNotEmpty) {
          filtered[entry.key] = entry.value!;
        }
      }
    }
    final uri = Uri.parse('$normalizedBase$normalizedPath');
    return filtered.isEmpty ? uri : uri.replace(queryParameters: filtered);
  }

  Map<String, String> _headers({bool includeJsonBody = false, bool includeAuth = true}) => {
        'Accept': 'application/json',
        if (includeJsonBody) 'Content-Type': 'application/json; charset=utf-8',
        if (includeAuth && token != null && token!.isNotEmpty) 'Authorization': 'Bearer $token',
      };

  String _decodeBody(http.Response response) {
    try {
      return utf8.decode(response.bodyBytes);
    } on FormatException {
      return response.body;
    }
  }

  dynamic _decodeResponse(http.Response response, {bool triggerUnauthorized = true}) {
    final bodyText = _decodeBody(response);
    if (response.statusCode == 401) {
      final msg = _extractErrorMessage(bodyText, 'Sessão expirada ou credenciais inválidas.');
      if (triggerUnauthorized) {
        token = null;
        onUnauthorized?.call();
      }
      throw ApiException(401, msg);
    }

    if (response.statusCode == 403) {
      throw ApiException(
        403,
        _extractErrorMessage(
          bodyText,
          'Você não tem permissão para acessar este recurso ou executar esta ação.',
        ),
      );
    }

    if (response.statusCode < 200 || response.statusCode >= 300) {
      throw ApiException(
        response.statusCode,
        _extractErrorMessage(bodyText, 'Erro ao comunicar com o servidor (${response.statusCode}).'),
      );
    }

    if (bodyText.trim().isEmpty) return null;
    return jsonDecode(bodyText);
  }

  String _extractErrorMessage(String bodyText, String fallback) {
    if (bodyText.trim().isEmpty) return fallback;
    try {
      final decoded = jsonDecode(bodyText);
      if (decoded is Map<String, dynamic>) {
        final detail = decoded['detail']?.toString();
        if (detail != null && detail.trim().isNotEmpty) return detail.trim();
        final title = decoded['title']?.toString();
        if (title != null && title.trim().isNotEmpty) return title.trim();
        final message = decoded['message']?.toString();
        if (message != null && message.trim().isNotEmpty) return message.trim();
      }
    } catch (_) {
      // Fallback to raw status message when response is not JSON.
    }
    return fallback;
  }

  Future<dynamic> _get(String path, [Map<String, String?>? query]) async {
    final response = await httpClient.get(_buildUri(path, query), headers: _headers());
    return _decodeResponse(response);
  }

  Future<dynamic> _post(
    String path, {
    Map<String, dynamic>? body,
    bool includeAuth = true,
    bool triggerUnauthorized = true,
  }) async {
    final response = await httpClient.post(
      _buildUri(path),
      headers: _headers(includeJsonBody: body != null, includeAuth: includeAuth),
      body: body != null ? jsonEncode(body) : null,
    );
    return _decodeResponse(response, triggerUnauthorized: triggerUnauthorized);
  }

  Future<dynamic> _put(
    String path, {
    Map<String, dynamic>? body,
  }) async {
    final response = await httpClient.put(
      _buildUri(path),
      headers: _headers(includeJsonBody: body != null),
      body: body != null ? jsonEncode(body) : null,
    );
    return _decodeResponse(response);
  }

  @override
  Future<LoginResult> login(String login, String password) async {
    final json = await _post(
      '/auth/login',
      body: {'login': login.trim(), 'password': password},
      includeAuth: false,
      triggerUnauthorized: false,
    ) as Map<String, dynamic>;
    final result = LoginResult.fromJson(json);
    token = result.token;
    return result;
  }

  @override
  Future<void> logout() async {
    try {
      if (token != null && token!.isNotEmpty) {
        await _post('/auth/logout', triggerUnauthorized: false);
      }
    } finally {
      token = null;
    }
  }

  @override
  Future<ManagerProfile> getMe() async {
    final json = await _get('/auth/me') as Map<String, dynamic>;
    return ManagerProfile.fromJson(json);
  }

  @override
  Future<List<RegionSummary>> getRegions({String? bedType, String? month}) async {
    final list = await _get('/regions', {'bedType': bedType, 'month': month}) as List<dynamic>;
    return list.whereType<Map<String, dynamic>>().map(RegionSummary.fromJson).toList();
  }

  @override
  Future<List<String>> getAvailableMonths(String regionCode, {required String bedType}) async {
    final list = await _get('/regions/$regionCode/months', {'bedType': bedType}) as List<dynamic>;
    return list.cast<String>();
  }

  @override
  Future<RegionalOverview> getRegionalOverview(String regionCode, {String? bedType, String? month}) async {
    final json = await _get('/regions/$regionCode/overview', {'bedType': bedType, 'month': month}) as Map<String, dynamic>;
    return RegionalOverview.fromJson(json);
  }

  @override
  Future<MunicipalityForecast> getMunicipalityForecast(
    String regionCode, {
    String? municipalityId,
    String? bedType,
    String? month,
  }) async {
    final json = await _get('/regions/$regionCode/forecasts', {
      'municipalityId': municipalityId,
      'bedType': bedType,
      'month': month,
    }) as Map<String, dynamic>;
    return MunicipalityForecast.fromJson(json);
  }

  @override
  Future<MunicipalityDetail> getMunicipalityDetail(String ibge6, {String? bedType, String? month}) async {
    final json = await _get('/municipalities/$ibge6', {'bedType': bedType, 'month': month}) as Map<String, dynamic>;
    return MunicipalityDetail.fromJson(json);
  }

  @override
  Future<List<ReceiverMunicipality>> getReceivers(String ibge6, {String? bedType, String? month}) async {
    final list = await _get('/municipalities/$ibge6/receivers', {'bedType': bedType, 'month': month}) as List<dynamic>;
    return list.whereType<Map<String, dynamic>>().map(ReceiverMunicipality.fromJson).toList();
  }

  @override
  Future<TransferSimulation> simulateTransfer({
    required String originId,
    required String destinationId,
    required String bedType,
    required int bedCount,
    String? referenceMonth,
  }) async {
    final json = await _post('/simulations/transfer', body: {
      'origem_id': originId,
      'destino_id': destinationId,
      'tipo_leito': bedType,
      'qtd_leitos': bedCount,
      if (referenceMonth != null) 'mes_referencia': referenceMonth,
    }) as Map<String, dynamic>;
    return TransferSimulation.fromJson(json);
  }

  @override
  Future<TransferDecisionRecord> recordTransferDecision({
    required String originId,
    required String destinationId,
    required String bedType,
    required int bedCount,
    required String decision,
    String? referenceMonth,
    String? note,
  }) async {
    final json = await _post('/transfers/decisions', body: {
      'origem_id': originId,
      'destino_id': destinationId,
      'tipo_leito': bedType,
      'qtd_leitos': bedCount,
      'decisao': decision,
      if (referenceMonth != null) 'mes_referencia': referenceMonth,
      if (note != null && note.trim().isNotEmpty) 'observacao': note.trim(),
    }) as Map<String, dynamic>;
    return TransferDecisionRecord.fromJson(json);
  }

  @override
  Future<List<TransferDecisionRecord>> getTransferDecisions({String? regionId}) async {
    final list = await _get('/transfers/decisions', {'regionId': regionId}) as List<dynamic>;
    return list.whereType<Map<String, dynamic>>().map(TransferDecisionRecord.fromJson).toList();
  }

  @override
  Future<DemoResetResult> resetDemo() async {
    final json = await _post('/demo/reset') as Map<String, dynamic>;
    return DemoResetResult.fromJson(json);
  }

  @override
  Future<DataGovernance> getDataGovernance({String? month, String? regionId, String? bedType}) async {
    final json = await _get('/data/governance', {
      'month': month,
      'regionId': regionId,
      'bedType': bedType,
    }) as Map<String, dynamic>;
    return DataGovernance.fromJson(json);
  }

  @override
  Future<AgentStatus> getAgentStatus() async {
    final json = await _get('/agent/status') as Map<String, dynamic>;
    return AgentStatus.fromJson(json);
  }

  @override
  Future<AgentChatResult> sendAgentMessage({
    required String message,
    String? regionId,
    String? referenceMonth,
    String? bedType,
    String? originMunicipalityId,
    AgentConversationContext? conversationContext,
  }) async {
    final json = await _post('/agent/chat', body: {
      'message': message,
      if (regionId != null) 'regiao_id': regionId,
      if (referenceMonth != null) 'mes_referencia': referenceMonth,
      if (bedType != null) 'tipo_leito': bedType,
      if (originMunicipalityId != null) 'municipio_origem_id': originMunicipalityId,
      if (conversationContext != null) 'contexto_conversa': conversationContext.toJson(),
    }) as Map<String, dynamic>;
    return AgentChatResult.fromJson(json);
  }

  @override
  Future<List<UserSummary>> listUsers() async {
    final list = await _get('/users') as List<dynamic>;
    return list.whereType<Map<String, dynamic>>().map(UserSummary.fromJson).toList();
  }

  @override
  Future<UserDetail> getUserDetail(int userId) async {
    final json = await _get('/users/$userId') as Map<String, dynamic>;
    return UserDetail.fromJson(json);
  }

  @override
  Future<UserDetail> createUser({
    required String name,
    required String login,
    required String email,
    required String role,
    required String password,
    String? defaultRegionCode,
    List<ModulePermissionInput>? modules,
    List<int>? functions,
  }) async {
    final json = await _post('/users', body: {
      'nome': name.trim(),
      'login': login.trim(),
      'email': email.trim(),
      'perfil': role,
      'senha': password,
      if (defaultRegionCode != null && defaultRegionCode.isNotEmpty) 'regiao_padrao': defaultRegionCode,
      if (modules != null) 'modulos': [for (final m in modules) m.toJson()],
      if (functions != null) 'funcoes': functions,
    }) as Map<String, dynamic>;
    return UserDetail.fromJson(json);
  }

  @override
  Future<void> updateUser(
    int userId, {
    required String name,
    required String login,
    required String email,
    required String role,
    String? defaultRegionCode,
    String? password,
    List<ModulePermissionInput>? modules,
    List<int>? functions,
  }) async {
    await _put('/users/$userId', body: {
      'nome': name.trim(),
      'login': login.trim(),
      'email': email.trim(),
      'perfil': role,
      if (defaultRegionCode != null && defaultRegionCode.isNotEmpty) 'regiao_padrao': defaultRegionCode,
      if (password != null && password.isNotEmpty) 'senha': password,
      if (modules != null) 'modulos': [for (final m in modules) m.toJson()],
      if (functions != null) 'funcoes': functions,
    });
  }

  @override
  Future<void> updateUserStatus(int userId, bool active) async {
    await _put('/users/$userId/status', body: {'ativo': active});
  }

  @override
  Future<PermissionsCatalog> getPermissionsCatalog() async {
    final json = await _get('/permissions/catalog') as Map<String, dynamic>;
    return PermissionsCatalog.fromJson(json);
  }

  @override
  Future<UserPermissions> getUserPermissions(int userId) async {
    final json = await _get('/permissions/users/$userId') as Map<String, dynamic>;
    return UserPermissions.fromJson(json);
  }

  @override
  Future<void> saveUserPermissions(int userId, UserPermissions permissions) async {
    await _put('/permissions/users/$userId', body: permissions.toJson());
  }

  @override
  Future<void> copyPermissions({
    required int sourceUserId,
    required List<int> targetUserIds,
    bool merge = false,
  }) async {
    await _post('/permissions/copy', body: {
      'origem_usuario_id': sourceUserId,
      'destinos_usuario_ids': targetUserIds,
      'somar': merge,
    });
  }

  @override
  Future<void> applyBulkPermissions({
    required List<int> userIds,
    required List<int> moduleIds,
    required List<String> healthRegionCodes,
    required List<int> functionIds,
    required bool grant,
  }) async {
    await _post('/permissions/bulk', body: {
      'usuario_ids': userIds,
      'modulos': moduleIds,
      'regioes': healthRegionCodes,
      'funcoes': functionIds,
      'liberar': grant,
    });
  }
}
