import 'dart:async';
import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:sauru/data.dart';
import 'package:sauru/main.dart';
import 'package:sauru/services/api_client.dart';
import 'package:sauru/state.dart';
import 'package:sauru/theme.dart';
import 'package:sauru/widgets/charts.dart';

void main() {
  group('DTO JSON parsing (AGENTS.md §2 & ApiDtos.cs)', () {
    test('parses the monthly capacity window and pressure above 100%', () {
      final forecast = MunicipalityForecast.fromJson({
        'demanda_capacidade': {
          'inicio_janela': '2026-07-01',
          'fim_janela': '2026-07-31',
          'granularidade': 'mensal',
          'competencia_capacidade': '2026-06',
          'leitos_sus_referencia': 10,
          'demanda_leitos_dia': 350,
          'capacidade_leitos_dia': 310,
          'margem_leitos_dia': 0,
          'deficit_leitos_dia': 40,
          'pressao_percentual': 112.9,
          'status': 'Crítico',
          'competencias_sazonais': 2,
        },
      }).bedDayForecast!;

      expect(forecast.windowStart, DateTime.utc(2026, 7, 1));
      expect(forecast.windowEnd, DateTime.utc(2026, 7, 31));
      expect(forecast.demandBedDays, 350);
      expect(forecast.capacityBedDays, 310);
      expect(forecast.deficitBedDays, 40);
      expect(forecast.pressurePercent, 112.9);
      expect(MunicipalityForecast.fromJson({}).bedDayForecast, isNull);
    });

    test('parses BedOccupancyIndicator with required Portuguese JSON contract fields', () {
      final indicator = BedOccupancyIndicator.fromJson({
        'tipo_leito': 'uti_adulto',
        'taxa_ocupacao': 90.0,
        'leitos_totais': 10,
        'leitos_ocupados': 9,
        'leitos_disponiveis': 1,
        'status': 'Crítico',
        'fonte': 'CNES + SIH/SUS',
        'simulado': false,
      });

      expect(indicator.bedType, BedTypes.adultIcu);
      expect(indicator.occupancyRate, 90.0);
      expect(indicator.totalBeds, 10);
      expect(indicator.occupiedBeds, 9);
      expect(indicator.availableBeds, 1);
      expect(indicator.status, OccupancyStatuses.critical);
      expect(indicator.source, 'CNES + SIH/SUS');
      expect(indicator.simulated, isFalse);
    });

    test('distinguishes 0% occupancy from a missing estimate', () {
      final zero = BedOccupancyIndicator.fromJson({
        'taxa_ocupacao': 0,
        'leitos_totais': 10,
        'leitos_disponiveis': 10,
        'ocupacao_disponivel': true,
      });
      final missing = BedOccupancyIndicator.fromJson({
        'taxa_ocupacao': 0,
        'leitos_totais': 10,
        'status': 'Normal',
        'ocupacao_disponivel': false,
      });

      expect(fmtOccupancy(zero.estimatedRate), '0,0%');
      expect(zero.status, OccupancyStatuses.normal);
      expect(zero.availableBeds, 10);
      expect(fmtOccupancy(missing.estimatedRate), 'Sem dados');
      expect(missing.status, OccupancyStatuses.noData);
      expect(occupancyStatusColor(missing.estimatedRate), C.muted);
    });

    test('parses RegionalOverview with KPIs, critical alerts, capacity series, and territory map', () {
      final overview = RegionalOverview.fromJson({
        'regiao': {
          'regiao_id': '42008',
          'nome': 'Meio Oeste',
          'macrorregiao_nome': 'MEIO OESTE',
          'total_municipios': 13,
          'total_hospitais_com_leito': 3,
        },
        'tipo_leito': 'uti_adulto',
        'mes_referencia': '2026-06',
        'atualizado_em': '2026-07-01T12:00:00Z',
        'kpis': {
          'taxa_ocupacao': 70.0,
          'leitos_totais': 50,
          'leitos_ocupados': 35,
          'leitos_disponiveis': 15,
          'municipios_em_risco': 1,
          'total_municipios': 13,
          'alertas_ativos': 1,
          'alertas_criticos': 1,
          'internacoes_mes': 1824,
          'variacao_ocupacao_pp': 4.2,
        },
        'alertas': [
          {
            'alerta_id': '420360-uti_adulto-2026-06',
            'municipio_id': '420360',
            'codigo_ibge': '420360',
            'municipio_nome': 'Campos Novos',
            'hospital_cnes': '2379767',
            'hospital_nome': 'FUNDACAO HOSPITALAR DR JOSE ATHANAZIO',
            'tipo_leito': 'uti_adulto',
            'motivo': 'Ocupação atual de 90,0% acima do limite crítico de 85,0%.',
            'indicador_atual': {
              'tipo_leito': 'uti_adulto',
              'taxa_ocupacao': 90.0,
              'leitos_totais': 10,
              'leitos_ocupados': 9,
              'leitos_disponiveis': 1,
              'status': 'Crítico',
              'fonte': 'CNES + SIH/SUS',
              'simulado': false,
            },
            'indicador_previsto_7d': {
              'tipo_leito': 'uti_adulto',
              'taxa_ocupacao': 100.0,
              'leitos_totais': 10,
              'leitos_ocupados': 10,
              'leitos_disponiveis': 0,
              'status': 'Crítico',
              'fonte': 'SIH/SUS + CNES',
              'simulado': true,
            },
            'internacoes_previstas_7d': 97,
            'calculado_em': '2026-07-01T12:00:00Z',
            'fonte': 'CNES + SIH/SUS',
            'simulado': false,
          }
        ],
        'municipios': [
          {
            'municipio_id': '420360',
            'codigo_ibge': '420360',
            'codigo_ibge7': '4203600',
            'nome': 'Campos Novos',
            'regiao_saude_id': '42008',
            'regiao_saude_nome': 'Meio Oeste',
            'macrorregiao_nome': 'MEIO OESTE',
            'latitude': -27.399,
            'longitude': -51.224,
            'hospital_cnes': '2379767',
            'hospital_nome': 'FUNDACAO HOSPITALAR DR JOSE ATHANAZIO',
            'hospitais': [
              {
                'cnes': '2379767',
                'nome': 'FUNDACAO HOSPITALAR DR JOSE ATHANAZIO',
                'indicador_atual': {
                  'tipo_leito': 'uti_adulto',
                  'taxa_ocupacao': 90.0,
                  'leitos_totais': 10,
                  'leitos_ocupados': 9,
                  'leitos_disponiveis': 1,
                  'status': 'Crítico',
                  'fonte': 'CNES + SIH/SUS',
                  'simulado': false,
                }
              }
            ],
            'indicador_atual': {
              'tipo_leito': 'uti_adulto',
              'taxa_ocupacao': 90.0,
              'leitos_totais': 10,
              'leitos_ocupados': 9,
              'leitos_disponiveis': 1,
              'status': 'Crítico',
              'fonte': 'CNES + SIH/SUS',
              'simulado': false,
            },
            'indicador_previsto_7d': {
              'tipo_leito': 'uti_adulto',
              'taxa_ocupacao': 100.0,
              'leitos_totais': 10,
              'leitos_ocupados': 10,
              'leitos_disponiveis': 0,
              'status': 'Crítico',
              'fonte': 'SIH/SUS + CNES',
              'simulado': true,
            },
            'tendencia_percentual': 6.1,
            'populacao': 36932,
            'internacoes_mes': 439,
            'fonte': 'CNES + SIH/SUS + IBGE',
            'simulado': false,
          }
        ],
        'serie_capacidade': [
          {
            'mes': '2026-06',
            'rotulo': 'Jun/26',
            'demanda_internacoes': 1824,
            'leitos_sus': 50,
            'taxa_ocupacao': 70.0,
          }
        ],
        'mapa_territorios': [
          {
            'polo': 'Lages',
            'macrorregiao': 'Meio Oeste e Serra',
            'taxa_ocupacao': 70.0,
            'status': 'Normal',
            'leitos_totais': 50,
            'leitos_ocupados': 35,
            'regiao_principal_id': '42008',
          }
        ],
        'fonte': 'CNES + SIH/SUS + IBGE',
        'simulado': false,
      });

      expect(overview.region.regionId, '42008');
      expect(overview.kpis.occupancyRate, 70.0);
      expect(overview.kpis.totalBeds, 50);
      expect(overview.kpis.occupiedBeds, 35);
      expect(overview.kpis.availableBeds, 15);
      expect(overview.alerts, hasLength(1));
      expect(overview.alerts.first.municipalityName, 'Campos Novos');
      expect(overview.alerts.first.currentIndicator.occupancyRate, 90.0);
      expect(overview.capacitySeries.first.label, 'Jun/26');
      expect(overview.territoryMap.first.hub, 'Lages');
    });

    test('parses TransferSimulation including RN-08 block and before/after indicators', () {
      final sim = TransferSimulation.fromJson({
        'viavel': false,
        'motivo_bloqueio': 'Transferência bloqueada (RN-08): destino atingiria 85,0%.',
        'origem_id': '420360',
        'origem_nome': 'Campos Novos',
        'destino_id': '420900',
        'destino_nome': 'Joaçaba',
        'tipo_leito': 'uti_adulto',
        'mes_referencia': '2026-06',
        'qtd_leitos': 8,
        'distancia_km': 37.5,
        'origem_antes': {
          'tipo_leito': 'uti_adulto',
          'taxa_ocupacao': 90.0,
          'leitos_totais': 10,
          'leitos_ocupados': 9,
          'leitos_disponiveis': 1,
          'status': 'Crítico',
          'fonte': 'CNES + SIH/SUS',
          'simulado': false,
        },
        'origem_depois': {
          'tipo_leito': 'uti_adulto',
          'taxa_ocupacao': 10.0,
          'leitos_totais': 10,
          'leitos_ocupados': 1,
          'leitos_disponiveis': 9,
          'status': 'Normal',
          'fonte': 'Simulação SAURU',
          'simulado': true,
        },
        'destino_antes': {
          'tipo_leito': 'uti_adulto',
          'taxa_ocupacao': 65.0,
          'leitos_totais': 40,
          'leitos_ocupados': 26,
          'leitos_disponiveis': 14,
          'status': 'Normal',
          'fonte': 'CNES + SIH/SUS',
          'simulado': false,
        },
        'destino_depois': {
          'tipo_leito': 'uti_adulto',
          'taxa_ocupacao': 85.0,
          'leitos_totais': 40,
          'leitos_ocupados': 34,
          'leitos_disponiveis': 6,
          'status': 'Atenção',
          'fonte': 'Simulação SAURU',
          'simulado': true,
        },
        'justificativa': 'Transferência bloqueada (RN-08): destino atingiria 85,0%.',
        'fonte': 'Simulação SAURU (CNES + SIH/SUS)',
        'simulado': true,
      });

      expect(sim.feasible, isFalse);
      expect(sim.blockReason, contains('85,0%'));
      expect(sim.originBefore.occupancyRate, 90.0);
      expect(sim.destinationAfter.occupancyRate, 85.0);
      expect(sim.simulated, isTrue);
    });

    test('parses AgentChatResult with executed tools and suggested action', () {
      final agent = AgentChatResult.fromJson({
        'reply': 'Recomendo transferir 2 leitos de UTI Adulto de Campos Novos para Joaçaba.',
        'mode': 'local_fallback',
        'tools_executed': [
          {
            'tool': 'consultar_previsao_regional',
            'arguments_json': '{"regiao_id":"42008"}',
            'summary': '1 alerta crítico encontrado em Campos Novos (90,0%).',
          },
          {
            'tool': 'buscar_municipios_receptores',
            'arguments_json': '{"municipio_origem_id":"420360"}',
            'summary': 'Joaçaba disponível a 37,5 km.',
          },
          {
            'tool': 'simular_transferencia',
            'arguments_json': '{"origem_id":"420360","destino_id":"420900","qtd_leitos":2}',
            'summary': 'Simulação viável: 90,0% -> 70,0% e 65,0% -> 70,0%.',
          },
        ],
        'suggested_action': {
          'origem_id': '420360',
          'origem_nome': 'Campos Novos',
          'destino_id': '420900',
          'destino_nome': 'Joaçaba',
          'tipo_leito': 'uti_adulto',
          'qtd_leitos': 2,
          'mes_referencia': '2026-06',
        },
        'guardrail_applied': false,
      });

      expect(agent.mode, 'local_fallback');
      expect(agent.toolsExecuted, hasLength(3));
      expect(agent.toolsExecuted.first.tool, 'consultar_previsao_regional');
      expect(agent.suggestedAction, isNotNull);
      expect(agent.suggestedAction!.originId, '420360');
      expect(agent.suggestedAction!.destinationId, '420900');
      expect(agent.suggestedAction!.bedCount, 2);
      expect(agent.guardrailApplied, isFalse);
      expect(agent.followUpSuggestions, isEmpty);
      expect(agent.suggestedRegionSwitch, isNull);
    });

    test('parses AgentChatResult multi-turn context, follow-up chips, and cross-CIR region switch hint', () {
      final result = AgentChatResult.fromJson({
        'reply': 'Videira está em 83,3% (Atenção).',
        'mode': 'local_fallback',
        'tools_executed': [],
        'suggested_action': null,
        'guardrail_applied': false,
        'sugestoes_proximas': ['Previsão de 7 dias para Videira', 'E em leito clínico?'],
        'troca_ambiente_sugerida': {'regiao_id': '42009', 'nome': 'Alto Vale do Rio do Peixe'},
        'contexto_conversa': {
          'ultima_intencao': 'MunicipalityStatusDetail',
          'ultima_regiao_id': '42009',
          'ultima_origem_id': '421930',
          'ultimo_tipo_leito': 'uti_adulto',
          'ultima_qtd_leitos': 2,
          'ultimos_receptores_ids': ['420900'],
        },
      });

      expect(result.followUpSuggestions, ['Previsão de 7 dias para Videira', 'E em leito clínico?']);
      expect(result.suggestedRegionSwitch, isNotNull);
      expect(result.suggestedRegionSwitch!.regionId, '42009');
      expect(result.conversationContext, isNotNull);
      expect(result.conversationContext!.lastRegionId, '42009');
      expect(result.conversationContext!.lastBedCount, 2);
      expect(result.conversationContext!.toJson()['ultima_origem_id'], '421930');
    });

    test('parses LoginResult and ManagerProfile with regiao_padrao, permissions, functions, and PT-BR role labels', () {
      final login = LoginResult.fromJson({
        'token': 'jwt-standard-token',
        'expiresAt': '2026-12-10T00:00:00Z',
        'name': 'Usuário Padrão Meio Oeste',
        'email': 'usuario@saude.sc.gov.br',
        'role': 'StandardUser',
        'regiao_padrao': '42008',
        'permissions': [
          {
            'regiao_saude_id': '42008',
            'modulo_id': 1,
            'modulo_codigo': 'overview',
            'modulo_nome': 'Visão geral',
            'menu': true,
            'ordem': 1,
          },
        ],
        'functions': [],
      });

      expect(login.defaultRegionCode, '42008');
      expect(login.permissions, hasLength(1));
      expect(login.permissions.first.healthRegionId, '42008');
      expect(login.permissions.first.moduleId, AppModules.overview);
      expect(login.permissions.first.moduleCode, 'overview');
      expect(login.permissions.first.inMenu, isTrue);
      expect(login.functions, isEmpty);

      final profile = ManagerProfile.fromJson({
        'id': 2,
        'login': 'usuario.padrao',
        'name': 'Usuário Padrão Meio Oeste',
        'email': 'usuario@saude.sc.gov.br',
        'role': 'StandardUser',
        'regiao_padrao': '42008',
        'permissions': [
          {
            'regiao_saude_id': '42008',
            'modulo_id': 1,
            'modulo_codigo': 'overview',
            'modulo_nome': 'Visão geral',
            'menu': true,
            'ordem': 1,
          },
        ],
        'functions': [1, 5],
      });

      expect(profile.roleLabel, 'Usuário Comum');
      expect(UserRoles.label(UserRoles.regionalManager), 'Gestor Regional');
      expect(UserRoles.label(UserRoles.standardUser), 'Usuário Comum');
      expect(profile.defaultRegionCode, '42008');
      expect(profile.permissions, hasLength(1));
      expect(profile.functions, [AppFunctions.runSimulation, AppFunctions.useAssistantAgent]);
    });

    test('parses UserSummary, UserDetail, PermissionsCatalog, and UserPermissions DTOs', () {
      final summary = UserSummary.fromJson({
        'id': 2,
        'login': 'usuario.padrao',
        'nome': 'Usuário Padrão',
        'email': 'usuario@saude.sc.gov.br',
        'perfil': 'StandardUser',
        'regiao_padrao': '42008',
        'ativo': true,
        'ultimo_acesso': '2026-07-01T10:00:00Z',
        'total_modulos': 1,
        'total_funcoes': 0,
        'criado_em': '2026-06-01T08:00:00Z',
      });

      expect(summary.id, 2);
      expect(summary.roleLabel, 'Usuário Comum');
      expect(summary.active, isTrue);
      expect(summary.moduleCount, 1);
      expect(summary.functionCount, 0);

      final detail = UserDetail.fromJson({
        'id': 2,
        'login': 'usuario.padrao',
        'nome': 'Usuário Padrão',
        'email': 'usuario@saude.sc.gov.br',
        'perfil': 'StandardUser',
        'regiao_padrao': '42008',
        'ativo': true,
        'criado_em': '2026-06-01T08:00:00Z',
        'modulos': [
          {'regiao_saude_id': '42008', 'modulo_id': 1},
        ],
        'funcoes': [1],
      });
      expect(detail.modules, hasLength(1));
      expect(detail.modules.first.moduleId, AppModules.overview);
      expect(detail.functions, [AppFunctions.runSimulation]);

      final catalog = PermissionsCatalog.fromJson({
        'modulos': [
          {'id': 1, 'codigo': 'overview', 'descricao': 'Visão geral', 'grupo': 'Monitoramento', 'ordem': 1, 'menu': true},
          {'id': 10, 'codigo': 'users', 'descricao': 'Usuários e permissões', 'grupo': 'Administração', 'ordem': 10, 'menu': false},
        ],
        'funcoes': [
          {'id': 1, 'modulo_id': 5, 'codigo': 'simulation.run', 'descricao': 'Simular transferência ("E se?")', 'detalhe': 'Permite simular remanejamentos.'},
        ],
        'regioes': [
          {'codigo': '42008', 'nome': 'Meio Oeste', 'macrorregiao': 'MEIO OESTE'},
        ],
        'regioes_administradas': ['42008'],
      });

      expect(catalog.modules, hasLength(2));
      expect(catalog.modules.last.id, AppModules.users);
      expect(catalog.modules.last.inMenu, isFalse);
      expect(catalog.functions.single.code, 'simulation.run');
      expect(catalog.regions.single.code, '42008');
      expect(catalog.managedRegionCodes, ['42008']);

      const perms = UserPermissions(
        modules: [ModulePermissionInput(healthRegionId: '42008', moduleId: AppModules.planning)],
        functions: [AppFunctions.runSimulation],
      );
      expect(perms.toJson(), {
        'modulos': [
          {'regiao_saude_id': '42008', 'modulo_id': 5},
        ],
        'funcoes': [1],
      });
    });
  });

  group('RN-04 status classification and exact colors', () {
    test('maps < 75% to Normal (#2E7D52)', () {
      expect(classifyOccupancyStatus(0.0), OccupancyStatuses.normal);
      expect(classifyOccupancyStatus(65.0), OccupancyStatuses.normal);
      expect(classifyOccupancyStatus(74.9), OccupancyStatuses.normal);
      expect(occupancyStatusColor(65.0), const Color(0xFF2E7D52));
      expect(occupancyStatusColor(74.9), C.statusNormal);
    });

    test('maps 75% to 85% inclusive to Atenção (#D99B26)', () {
      expect(classifyOccupancyStatus(75.0), OccupancyStatuses.attention);
      expect(classifyOccupancyStatus(80.5), OccupancyStatuses.attention);
      expect(classifyOccupancyStatus(85.0), OccupancyStatuses.attention);
      expect(occupancyStatusColor(75.0), const Color(0xFFD99B26));
      expect(occupancyStatusColor(85.0), C.statusAttention);
    });

    test('maps > 85% to Crítico (#D6453A)', () {
      expect(classifyOccupancyStatus(85.1), OccupancyStatuses.critical);
      expect(classifyOccupancyStatus(90.0), OccupancyStatuses.critical);
      expect(classifyOccupancyStatus(100.0), OccupancyStatuses.critical);
      expect(occupancyStatusColor(85.1), const Color(0xFFD6453A));
      expect(occupancyStatusColor(90.0), C.statusCritical);
    });
  });

  group('HttpSauruApiClient HTTP contract', () {
    test('queries available months by health region and bed type', () async {
      final mockHttp = MockClient((request) async {
        expect(request.method, 'GET');
        expect(request.url.path, '/api/regions/42008/months');
        expect(request.url.queryParameters, {'bedType': BedTypes.clinical});
        return http.Response('["2026-06","2026-04"]', 200);
      });
      final api = HttpSauruApiClient(baseUrl: '/api', httpClient: mockHttp);
      expect(await api.getAvailableMonths('42008', bedType: BedTypes.clinical), ['2026-06', '2026-04']);
    });

    test('sends Bearer token after login and invokes onUnauthorized on 401', () async {
      String? capturedAuthHeader;
      var unauthorizedCalled = false;

      final mockHttp = MockClient((request) async {
        if (request.url.path == '/api/auth/login') {
          return http.Response(
            jsonEncode({
              'token': 'jwt-demo-token',
              'expiresAt': '2026-12-10T00:00:00Z',
              'name': 'Gestor Regional SC',
              'email': 'gestor@sauru.saude.sc.gov.br',
              'role': 'Gestor Regional',
            }),
            200,
            headers: {'content-type': 'application/json'},
          );
        }

        capturedAuthHeader = request.headers['authorization'];
        if (request.url.path == '/api/regions') {
          return http.Response(
            jsonEncode({'title': 'Não autorizado', 'detail': 'Sessão expirada.'}),
            401,
            headers: {'content-type': 'application/problem+json'},
          );
        }
        return http.Response('Not Found', 404);
      });

      final client = HttpSauruApiClient(baseUrl: '/api', httpClient: mockHttp);
      client.onUnauthorized = () => unauthorizedCalled = true;

      final loginResult = await client.login('gestor', 'Sauru@2026');
      expect(loginResult.token, 'jwt-demo-token');
      expect(client.token, 'jwt-demo-token');

      await expectLater(
        () => client.getRegions(),
        throwsA(isA<ApiException>().having((e) => e.statusCode, 'statusCode', 401)),
      );
      expect(capturedAuthHeader, 'Bearer jwt-demo-token');
      expect(unauthorizedCalled, isTrue);
      expect(client.token, isNull);
    });

    test('handles 403 Forbidden with clear PT-BR message and calls users/permissions endpoints', () async {
      final recordedRequests = <String>[];
      Map<String, dynamic>? savedPermsBody;

      final mockHttp = MockClient((request) async {
        recordedRequests.add('${request.method} ${request.url.path}');
        if (request.url.path == '/api/simulations/transfer') {
          return http.Response('', 403);
        }
        if (request.method == 'GET' && request.url.path == '/api/users') {
          return http.Response(
            jsonEncode([
              {
                'id': 2,
                'login': 'usuario.padrao',
                'nome': 'Usuário Padrão',
                'email': 'usuario@saude.sc.gov.br',
                'perfil': 'StandardUser',
                'regiao_padrao': '42008',
                'ativo': true,
                'total_modulos': 1,
                'total_funcoes': 0,
                'criado_em': '2026-06-01T08:00:00Z',
              }
            ]),
            200,
            headers: {'content-type': 'application/json'},
          );
        }
        if (request.method == 'PUT' && request.url.path == '/api/permissions/users/2') {
          savedPermsBody = jsonDecode(request.body) as Map<String, dynamic>;
          return http.Response('', 204);
        }
        return http.Response('', 204);
      });

      final client = HttpSauruApiClient(baseUrl: '/api', httpClient: mockHttp)..token = 'jwt-token';

      await expectLater(
        () => client.simulateTransfer(
          originId: '420360',
          destinationId: '420900',
          bedType: BedTypes.adultIcu,
          bedCount: 2,
        ),
        throwsA(
          isA<ApiException>()
              .having((e) => e.statusCode, 'statusCode', 403)
              .having((e) => e.message.toLowerCase(), 'message', contains('permissão')),
        ),
      );

      final users = await client.listUsers();
      expect(users, hasLength(1));
      expect(users.first.login, 'usuario.padrao');

      await client.saveUserPermissions(
        2,
        const UserPermissions(
          modules: [ModulePermissionInput(healthRegionId: '42008', moduleId: AppModules.planning)],
          functions: [AppFunctions.runSimulation],
        ),
      );
      expect(savedPermsBody, {
        'modulos': [
          {'regiao_saude_id': '42008', 'modulo_id': 5},
        ],
        'funcoes': [1],
      });
      expect(recordedRequests, contains('PUT /api/permissions/users/2'));
    });
  });

  test('a late month response keeps the most recent region and date', () async {
    final api = _DelayedMonthApiClient()
      ..monthsByScope[('42007', BedTypes.clinical)] = ['2026-08'];
    final state = AppState(apiClient: api);
    addTearDown(state.dispose);
    expect(await state.login('gestor.regional', 'Sauru@2026'), isTrue);

    final pending = Completer<List<String>>();
    api.pendingMonths[('42008', BedTypes.clinical)] = pending;
    final oldRequest = state.setBedType(BedTypes.clinical);
    await state.selectRegion('42007');
    pending.complete(['2026-04']);
    await oldRequest;

    expect(state.selectedRegionId, '42007');
    expect(state.referenceMonth, '2026-08');
    expect(state.availableMonths, ['2026-08']);
    expect(api.overviewQueries.last, ('42007', BedTypes.clinical, '2026-08'));
    expect(api.overviewQueries, isNot(contains(('42008', BedTypes.clinical, '2026-04'))));
  });

  testWidgets('month filter follows available dates on mobile', (tester) async {
  tester.view.physicalSize = const Size(390, 844);
  tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    final api = FakeSauruApiClient()
      ..monthsByScope[('42008', BedTypes.adultIcu)] = ['2026-07', '2026-05']
      ..monthsByScope[('42008', BedTypes.clinical)] = ['2026-08', '2026-05']
      ..monthsByScope[('42007', BedTypes.clinical)] = [];
    await tester.pumpWidget(SauruApp(apiClient: api));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('login_identifier_field')), 'gestor.regional');
    await tester.enterText(find.byKey(const Key('login_password_field')), 'Sauru@2026');
    await tester.tap(find.byKey(const Key('login_submit_button')));
    await tester.pumpAndSettle();

    final monthFinder = find.byKey(const Key('reference_month_selector'));
    DropdownButton<String> monthDropdown() => tester.widget<DropdownButton<String>>(monthFinder);
    expect(monthDropdown().value, '2026-07');
    expect(monthDropdown().items?.map((item) => item.value), ['2026-07', '2026-05']);
    await tester.tap(monthFinder);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Mai/2026').last);
    await tester.pumpAndSettle();
    expect(api.overviewQueries.last, ('42008', BedTypes.adultIcu, '2026-05'));

    await tester.tap(find.byKey(const Key('bed_type_selector')));
    await tester.pumpAndSettle();
    await tester.tap(find.text(BedTypes.label(BedTypes.clinical)).last);
    await tester.pumpAndSettle();
    expect(monthDropdown().value, '2026-05');
    expect(monthDropdown().items?.map((item) => item.value), ['2026-08', '2026-05']);
    expect(api.overviewQueries.last, ('42008', BedTypes.clinical, '2026-05'));

    await tester.tap(find.byKey(const Key('region_selector')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('42007 · Grande Florianópolis').last);
    await tester.pumpAndSettle();
    expect(monthDropdown().value, isNull);
    expect(monthDropdown().onChanged, isNull);
    expect(find.text('Sem competências disponíveis'), findsOneWidget);
    expect(api.overviewQueries.last, ('42008', BedTypes.clinical, '2026-05'));
  });

  test('uma simulação atrasada não substitui o cenário usado na aprovação', () async {
    final api = _DelayedSimulationApiClient();
    final state = AppState(apiClient: api);
    addTearDown(state.dispose);
    expect(await state.login('gestor.regional', 'Sauru@2026'), isTrue);
    await state.openSimulationForMunicipality('420360', preferredDestinationId: '420900');
    expect(state.simulation?.bedCount, 2);

    final delayed = Completer<void>();
    api.pendingSimulations[3] = delayed;
    final oldRequest = state.setTransferBedCount(3);
    expect(state.simulating, isTrue);
    expect(state.simulation, isNull);
    expect(await state.submitDecision('approved'), isNull);
    expect(api.approvedDecisionsCount, 0);

    await state.setTransferBedCount(4);
    expect(state.simulation?.bedCount, 4);
    delayed.complete();
    await oldRequest;
    expect(state.simulation?.bedCount, 4);

    final decision = await state.submitDecision('approved');
    expect(decision?.bedCount, 4);
    expect(decision?.originId, '420360');
    expect(decision?.destinationId, '420900');
    expect(api.approvedDecisionsCount, 1);
  });

  group('End-to-end Flutter workflow with FakeApiClient', () {
    testWidgets('Login -> Overview critical alert -> Planning Before/After + RN-08 + RN-09 -> AgentDrawer apply',
        (tester) async {
      tester.view.physicalSize = const Size(1440, 1080);
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.reset);

      final fakeApi = FakeSauruApiClient();
      await tester.pumpWidget(SauruApp(apiClient: fakeApi));
      await tester.pumpAndSettle();

      // 1. LoginPage rendered first with visible demo credentials
      expect(find.byKey(const Key('login_submit_button')), findsOneWidget);
      expect(find.textContaining('gestor'), findsWidgets);

      await tester.enterText(find.byKey(const Key('login_identifier_field')), 'gestor.regional');
      await tester.enterText(find.byKey(const Key('login_password_field')), 'Sauru@2026');
      await tester.tap(find.byKey(const Key('login_submit_button')));
      await tester.pumpAndSettle();

      // 2. OverviewPage shows Critical Overload Alert at top (RN-06), CNES source badge (RN-10), and territory names on map
      expect(find.text('Visão geral da rede'), findsOneWidget);
      expect(find.textContaining('Campos Novos'), findsWidgets);
      expect(find.textContaining('90,0%'), findsWidgets);
      expect(find.text('Crítico'), findsWidgets);
      expect(find.textContaining('CNES'), findsWidgets);
      expect(tester.widget<HealthMap>(find.byType(HealthMap)).showLabels, isTrue);
      expect(find.byKey(const Key('header_profile_button')), findsNothing);
      expect(find.byKey(const Key('sidebar_profile_button')), findsOneWidget);
      expect(find.byKey(const Key('logout_button')), findsOneWidget);

      // 3. Navigate to PlanningPage via alert CTA or sidebar
      await tester.tap(find.byKey(const Key('alert_simulate_button_420360')));
      await tester.pumpAndSettle();

      expect(find.text('Simulação de redistribuição'), findsOneWidget);
      expect(find.textContaining('Antes'), findsWidgets);
      expect(find.textContaining('Depois'), findsWidgets);
      expect(find.textContaining('85%'), findsWidgets);
      expect(find.text('Simulado'), findsWidgets);
      expect(find.textContaining('Joaçaba'), findsWidgets);
      expect(find.textContaining('37,5 km'), findsWidgets);
      expect(find.textContaining('01/07/2026 a 31/07/2026'), findsOneWidget);
      expect(find.textContaining('62 leitos-dia remanejados'), findsOneWidget);
      expect(find.text('Origem sai da faixa crítica.'), findsOneWidget);
      expect(find.text('Destino fica abaixo de 85%.'), findsOneWidget);
      expect(find.textContaining('Sem histórico de fluxo'), findsOneWidget);

      final sliderFinder = find.byKey(const Key('transfer_bed_slider'));
      final slider = tester.widget<Slider>(sliderFinder);
      final callsBeforeDrag = fakeApi.simulateCalls;
      slider.onChanged!(3);
      slider.onChanged!(4);
      slider.onChanged!(2);
      await tester.pumpAndSettle();
      expect(fakeApi.simulateCalls, callsBeforeDrag);
      expect(find.byKey(const Key('approve_transfer_button')), findsNothing);
      tester.widget<Slider>(sliderFinder).onChangeEnd!(2);
      await tester.pumpAndSettle();
      expect(fakeApi.simulateCalls, callsBeforeDrag + 1);
      expect(fakeApi.lastSimulatedBeds, 2);

      // 4. Test RN-08 block: increase beds from 2 to 8 (destination reaches 85,0% -> blocked!)
      final increaseBtn = find.byKey(const Key('bed_count_increase'));
      for (var i = 0; i < 6; i++) {
        await tester.ensureVisible(increaseBtn);
        await tester.tap(increaseBtn);
        await tester.pumpAndSettle();
      }
      expect(fakeApi.lastSimulatedBeds, 8);

      expect(find.byKey(const Key('rn08_block_banner')), findsOneWidget);
      expect(find.textContaining('Transferência bloqueada'), findsWidgets);
      expect(find.text('Destino atinge ou supera 85%.'), findsOneWidget);
      final approveBtnWidget = tester.widget<FilledButton>(find.byKey(const Key('approve_transfer_button')));
      expect(approveBtnWidget.onPressed, isNull);

      // 5. Decrease back from 8 to 2 beds (viable: 90% -> 70% and 65% -> 70%) and Approve (RN-09)
      final decreaseBtn = find.byKey(const Key('bed_count_decrease'));
      for (var i = 0; i < 6; i++) {
        await tester.ensureVisible(decreaseBtn);
        await tester.tap(decreaseBtn);
        await tester.pumpAndSettle();
      }
      expect(fakeApi.lastSimulatedBeds, 2);

      final approveBtnFinder = find.byKey(const Key('approve_transfer_button'));
      await tester.ensureVisible(approveBtnFinder);
      expect(tester.widget<FilledButton>(approveBtnFinder).onPressed, isNotNull);
      await tester.tap(approveBtnFinder);
      await tester.pumpAndSettle();

      expect(fakeApi.approvedDecisionsCount, 1);
      // Origin dropped from 90,0% to 70,0% after approval
      expect(find.textContaining('70,0%'), findsWidgets);

      // 6. Open AgentDrawer, send prompt, verify top-only local mode badge, collapsed tools toggle, and apply suggestion
      await tester.tap(find.byKey(const Key('open_agent_drawer_button')));
      await tester.pumpAndSettle();

      // Local mode badge appears ONCE at the top of the drawer (API LLM offline) and NOT inside chat bubbles
      expect(find.byKey(const Key('agent_local_mode_badge')), findsOneWidget);
      expect(find.textContaining('Modo local'), findsOneWidget);

      expect(find.byKey(const Key('agent_input_field')), findsOneWidget);
      await tester.enterText(
        find.byKey(const Key('agent_input_field')),
        'Qual remanejamento seguro você recomenda para a região?',
      );
      await tester.tap(find.byKey(const Key('agent_send_button')));
      await tester.pumpAndSettle();

      // Still only ONE local mode indicator (at the top of the tab, never repeated per message)
      expect(find.textContaining('Modo local'), findsOneWidget);
      // Tools are collapsed by default to keep Q&A as the main focus; tapping toggle expands them
      expect(find.text('consultar_previsao_regional'), findsNothing);
      final toggleTools = find.byKey(const Key('toggle_tools_button')).last;
      await tester.ensureVisible(toggleTools);
      await tester.tap(toggleTools);
      await tester.pumpAndSettle();
      expect(find.textContaining('consultar_previsao_regional'), findsWidgets);
      expect(find.textContaining('buscar_municipios_receptores'), findsWidgets);
      expect(find.textContaining('simular_transferencia'), findsWidgets);

      // Follow-up chip appears and tapping it sends conversationContext on turn 2
      final chip0 = find.byKey(const Key('agent_followup_chip_0'));
      await tester.ensureVisible(chip0);
      await tester.tap(chip0);
      await tester.pumpAndSettle();
      expect(fakeApi.lastAgentConversationContext, isNotNull);
      expect(fakeApi.lastAgentConversationContext!.lastOriginId, '420360');
      expect(find.byKey(const Key('clear_agent_chat_button')), findsOneWidget);
      // Even after 2 assistant messages, the local mode badge still appears ONLY ONCE at the top
      expect(find.textContaining('Modo local'), findsOneWidget);

      final applyBtn = find.byKey(const Key('apply_agent_action_button')).last;
      await tester.ensureVisible(applyBtn);
      await tester.tap(applyBtn);
      await tester.pumpAndSettle();

      // Drawer closed and PlanningPage received suggested transfer (3 beds)
      expect(find.text('Simulação de redistribuição'), findsOneWidget);
      expect(fakeApi.lastSimulatedBeds, 3);
    });

    testWidgets('Navigates all 6 existing screens, rejects decision (RN-09), resets demo, and logs out cleanly',
        (tester) async {
      tester.view.physicalSize = const Size(1440, 1080);
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.reset);

      final fakeApi = FakeSauruApiClient();
      await tester.pumpWidget(SauruApp(apiClient: fakeApi));
      await tester.pumpAndSettle();

      await tester.tap(find.byKey(const Key('login_submit_button')));
      await tester.pumpAndSettle();

      // Mapa de saúde
      await tester.tap(find.text('Mapa de saúde'));
      await tester.pumpAndSettle();
      expect(find.text('Santa Catarina'), findsOneWidget);
      expect(find.textContaining('Joaçaba'), findsWidgets);

      // Previsões (RN-05)
      await tester.tap(find.text('Previsões'));
      await tester.pumpAndSettle();
      expect(find.text('Previsões assistenciais'), findsOneWidget);
      expect(find.textContaining('Calculado em'), findsOneWidget);
      expect(find.textContaining('01/07/2026 a 31/07/2026'), findsOneWidget);
      expect(find.text('350 leitos-dia'), findsOneWidget);
      expect(find.text('310 leitos-dia'), findsOneWidget);
      expect(find.text('112,9%'), findsOneWidget);
      expect(find.text('DÉFICIT PROJETADO'), findsOneWidget);

      // Municípios
      await tester.tap(find.text('Municípios'));
      await tester.pumpAndSettle();
      expect(find.textContaining('DIAGNÓSTICO MUNICIPAL'), findsOneWidget);
      expect(find.textContaining('Doenças do aparelho respiratório'), findsOneWidget);

      // Planejamento -> Recusar (RN-09 keeps occupancy unchanged)
      await tester.tap(find.text('Planejamento'));
      await tester.pumpAndSettle();
      final rejectBtn = find.byKey(const Key('reject_transfer_button'));
      await tester.ensureVisible(rejectBtn);
      await tester.tap(rejectBtn);
      await tester.pumpAndSettle();
      expect(fakeApi.camposNovosOccupied, 9);
      expect(fakeApi.joacabaOccupied, 26);

      // Dados e indicadores (RN-10)
      await tester.tap(find.text('Dados e indicadores'));
      await tester.pumpAndSettle();
      expect(find.textContaining('901.942'), findsWidgets);
      expect(find.textContaining('CNES'), findsWidgets);
      expect(find.text('Recusada'), findsWidgets);

      // Resetar demo + Sair
      await tester.tap(find.byKey(const Key('reset_demo_button')));
      await tester.pumpAndSettle();
      expect(fakeApi.decisions, isEmpty);

      await tester.tap(find.byKey(const Key('logout_button')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('login_submit_button')), findsOneWidget);
    });

    testWidgets('Standard user (overview 42008 only, 0 functions) sees restricted sidebar, no AI/Reset, PT-BR role label',
        (tester) async {
      tester.view.physicalSize = const Size(1440, 1080);
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.reset);

      final fakeApi = FakeSauruApiClient();
      await tester.pumpWidget(SauruApp(apiClient: fakeApi));
      await tester.pumpAndSettle();

      // Quick-fill chip for StandardUser on LoginPage
      await tester.tap(find.byKey(const Key('quick_fill_standard_user')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('login_submit_button')));
      await tester.pumpAndSettle();

      // Only Visão geral appears in sidebar
      expect(find.text('Visão geral'), findsWidgets);
      expect(find.text('Mapa de saúde'), findsNothing);
      expect(find.text('Previsões'), findsNothing);
      expect(find.text('Municípios'), findsNothing);
      expect(find.text('Planejamento'), findsNothing);
      expect(find.text('Dados e indicadores'), findsNothing);

      // Header hides Assistente IA and Resetar demo
      expect(find.byKey(const Key('open_agent_drawer_button')), findsNothing);
      expect(find.byKey(const Key('reset_demo_button')), findsNothing);

      // Profile card shows PT-BR role label
      expect(find.text('Usuário Comum'), findsOneWidget);

      // Forbidden endpoints were not called during boot
      expect(fakeApi.receiversCalls, 0);
      expect(fakeApi.decisionsQueryCalls, 0);
      expect(fakeApi.simulateCalls, 0);

      // Opening profile dialog shows ONLY "Minha conta" tab (no Usuários or Permissões)
      await tester.tap(find.byKey(const Key('sidebar_profile_button')));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('profile_tab_account')), findsOneWidget);
      expect(find.byKey(const Key('profile_tab_users')), findsNothing);
      expect(find.byKey(const Key('profile_tab_permissions')), findsNothing);
    });

    testWidgets('Simulation-only planner can simulate Before vs After, while Approve and Reject are hidden with notice',
        (tester) async {
      tester.view.physicalSize = const Size(1440, 1080);
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.reset);

      final fakeApi = FakeSauruApiClient();
      await tester.pumpWidget(SauruApp(apiClient: fakeApi));
      await tester.pumpAndSettle();

      await tester.enterText(find.byKey(const Key('login_identifier_field')), 'planejador.simulacao');
      await tester.enterText(find.byKey(const Key('login_password_field')), 'Sauru@2026');
      await tester.tap(find.byKey(const Key('login_submit_button')));
      await tester.pumpAndSettle();

      // Sidebar shows Visão geral + Planejamento only
      expect(find.text('Visão geral'), findsWidgets);
      expect(find.text('Planejamento'), findsOneWidget);
      expect(find.text('Previsões'), findsNothing);
      expect(find.byKey(const Key('open_agent_drawer_button')), findsNothing);
      expect(find.byKey(const Key('reset_demo_button')), findsNothing);

      // Open Planning and verify simulation runs
      await tester.tap(find.text('Planejamento'));
      await tester.pumpAndSettle();

      expect(find.text('Simulação de redistribuição'), findsOneWidget);
      expect(fakeApi.simulateCalls, greaterThanOrEqualTo(1));
      expect(find.textContaining('Antes'), findsWidgets);
      expect(find.textContaining('Depois'), findsWidgets);

      // Approve and Reject buttons are hidden and permission notice is displayed
      expect(find.byKey(const Key('approve_transfer_button')), findsNothing);
      expect(find.byKey(const Key('reject_transfer_button')), findsNothing);
      expect(find.byKey(const Key('planning_decision_permission_notice')), findsOneWidget);
    });

    testWidgets('ManagerProfileDialog opened exclusively from sidebar manages users and granular permissions without extra sidebar route',
        (tester) async {
      tester.view.physicalSize = const Size(1440, 1080);
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.reset);

      final fakeApi = FakeSauruApiClient();
      await tester.pumpWidget(SauruApp(apiClient: fakeApi));
      await tester.pumpAndSettle();

      await tester.tap(find.byKey(const Key('quick_fill_manager')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('login_submit_button')));
      await tester.pumpAndSettle();

      // Sidebar displays Gestor Regional PT-BR label and has NO extra Usuários route
      expect(find.text('Gestor Regional'), findsOneWidget);
      expect(find.text('Usuários'), findsNothing);

      // Open dialog via sidebar profile card
      await tester.tap(find.byKey(const Key('sidebar_profile_button')));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('profile_tab_account')), findsOneWidget);
      expect(find.byKey(const Key('profile_tab_users')), findsOneWidget);
      expect(find.byKey(const Key('profile_tab_permissions')), findsOneWidget);

      // Switch to Usuários tab -> verify list, self-protection, create user, toggle status
      await tester.tap(find.byKey(const Key('profile_tab_users')));
      await tester.pumpAndSettle();

      expect(find.text('Usuário Padrão Meio Oeste'), findsOneWidget);
      expect(find.text('Ativo'), findsWidgets);

      // Manager cannot deactivate self (button disabled)
      final selfToggleBtn = tester.widget<OutlinedButton>(find.byKey(const Key('toggle_user_status_1')));
      expect(selfToggleBtn.onPressed, isNull);

      // Toggle standard user status -> Inativo
      await tester.tap(find.byKey(const Key('toggle_user_status_2')));
      await tester.pumpAndSettle();
      expect(fakeApi.lastStatusUpdateUserId, 2);
      expect(fakeApi.lastStatusUpdateActive, isFalse);

      // Create new user
      await tester.tap(find.byKey(const Key('new_user_button')));
      await tester.pumpAndSettle();

      await tester.enterText(find.byKey(const Key('user_form_name')), 'Analista Serra');
      await tester.enterText(find.byKey(const Key('user_form_login')), 'analista.serra');
      await tester.enterText(find.byKey(const Key('user_form_email')), 'analista.serra@saude.sc.gov.br');
      await tester.enterText(find.byKey(const Key('user_form_password')), 'Analista@2026');
      await tester.tap(find.byKey(const Key('user_form_save_button')));
      await tester.pumpAndSettle();

      expect(fakeApi.createdUsersCount, 1);
      expect(find.text('Analista Serra'), findsOneWidget);

      // Switch to Permissões tab -> grant Planning in 42008 + RunSimulation to usuario.padrao (id 2)
      await tester.tap(find.byKey(const Key('profile_tab_permissions')));
      await tester.pumpAndSettle();

      final planningToggle = find.byKey(const Key('perm_module_toggle_5'));
      await tester.ensureVisible(planningToggle);
      await tester.tap(planningToggle);
      await tester.pumpAndSettle();

      final runSimToggle = find.byKey(const Key('perm_function_1'));
      await tester.ensureVisible(runSimToggle);
      await tester.tap(runSimToggle);
      await tester.pumpAndSettle();

      final savePermsBtn = find.byKey(const Key('save_permissions_button'));
      await tester.ensureVisible(savePermsBtn);
      await tester.tap(savePermsBtn);
      await tester.pumpAndSettle();

      expect(fakeApi.lastSavedPermissionsUserId, 2);
      expect(
        fakeApi.lastSavedPermissions!.modules.any((m) => m.moduleId == AppModules.planning && m.healthRegionId == '42008'),
        isTrue,
      );
      expect(fakeApi.lastSavedPermissions!.functions, contains(AppFunctions.runSimulation));

      // Copy permissions (Somar) from manager (id 1) to usuario.padrao (id 2)
      await tester.tap(find.byKey(const Key('open_copy_permissions_button')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('copy_mode_merge')));
      await tester.pumpAndSettle();
      final copyTarget = find.byKey(const Key('copy_target_user_2'));
      await tester.ensureVisible(copyTarget);
      await tester.tap(copyTarget);
      await tester.pumpAndSettle();
      final copySubmit = find.byKey(const Key('copy_permissions_submit'));
      await tester.ensureVisible(copySubmit);
      await tester.tap(copySubmit);
      await tester.pumpAndSettle();
      expect(fakeApi.copyCalls, 1);
      expect(fakeApi.lastCopyMerge, isTrue);

      // Bulk permissions (Liberar) for usuario.padrao (id 2)
      await tester.tap(find.byKey(const Key('open_bulk_permissions_button')));
      await tester.pumpAndSettle();
      final bulkTarget = find.byKey(const Key('bulk_target_user_2'));
      await tester.ensureVisible(bulkTarget);
      await tester.tap(bulkTarget);
      await tester.pumpAndSettle();
      final bulkMod = find.byKey(const Key('bulk_module_3'));
      await tester.ensureVisible(bulkMod);
      await tester.tap(bulkMod);
      await tester.pumpAndSettle();
      final bulkSubmit = find.byKey(const Key('bulk_permissions_submit'));
      await tester.ensureVisible(bulkSubmit);
      await tester.tap(bulkSubmit);
      await tester.pumpAndSettle();
      expect(fakeApi.bulkCalls, 1);
      expect(fakeApi.lastBulkGrant, isTrue);

      // Close dialog and verify profile/logout buttons remain exclusively in sidebar (absent from header)
      await tester.tap(find.byKey(const Key('profile_dialog_close')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('profile_tab_account')), findsNothing);
      expect(find.byKey(const Key('header_profile_button')), findsNothing);
      expect(find.byKey(const Key('sidebar_profile_button')), findsOneWidget);
      expect(find.byKey(const Key('logout_button')), findsOneWidget);
    });

    testWidgets('Data-only user auto-lands on Dados e indicadores without calling forbidden overview or decisions endpoints',
        (tester) async {
      tester.view.physicalSize = const Size(1440, 1080);
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.reset);

      final fakeApi = FakeSauruApiClient();
      await tester.pumpWidget(SauruApp(apiClient: fakeApi));
      await tester.pumpAndSettle();

      await tester.enterText(find.byKey(const Key('login_identifier_field')), 'somente.dados');
      await tester.enterText(find.byKey(const Key('login_password_field')), 'Sauru@2026');
      await tester.tap(find.byKey(const Key('login_submit_button')));
      await tester.pumpAndSettle();

      expect(find.text('Dados e indicadores'), findsWidgets);
      expect(find.text('Visão geral'), findsNothing);
      expect(find.textContaining('901.942'), findsWidgets);
      expect(find.textContaining('Histórico restrito'), findsOneWidget);
      expect(fakeApi.overviewCalls, 0);
      expect(fakeApi.decisionsQueryCalls, 0);
    });

    testWidgets('Smartphone layout (390x844) renders all 6 screens, AgentDrawer, and sidebar profile/logout without overflow',
        (tester) async {
      tester.view.physicalSize = const Size(390, 844);
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.reset);

      final fakeApi = FakeSauruApiClient();
      await tester.pumpWidget(SauruApp(apiClient: fakeApi));
      await tester.pumpAndSettle();

      await tester.tap(find.byKey(const Key('login_submit_button')));
      await tester.pumpAndSettle();
      expect(tester.takeException(), isNull);

      // Profile and logout are absent from the mobile header and live exclusively inside the sidebar drawer
      expect(find.byKey(const Key('header_profile_button')), findsNothing);
      expect(find.byKey(const Key('sidebar_profile_button')), findsNothing);
      expect(find.byKey(const Key('logout_button')), findsNothing);

      // Open mobile drawer and verify profile card + logout button render cleanly and open ManagerProfileDialog
      await tester.tap(find.byIcon(Icons.menu));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('sidebar_profile_button')), findsOneWidget);
      expect(find.byKey(const Key('logout_button')), findsOneWidget);
      expect(tester.takeException(), isNull);

      await tester.tap(find.byKey(const Key('sidebar_profile_button')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('profile_tab_account')), findsOneWidget);
      expect(find.byKey(const Key('profile_tab_users')), findsOneWidget);
      expect(find.byKey(const Key('profile_tab_permissions')), findsOneWidget);

      await tester.tap(find.byKey(const Key('profile_tab_users')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('users_search_field')), findsOneWidget);

      await tester.tap(find.byKey(const Key('profile_tab_permissions')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('permissions_user_selector')), findsOneWidget);

      await tester.tap(find.byKey(const Key('profile_dialog_close')));
      await tester.pumpAndSettle();

      // Navigate through remaining screens via mobile drawer
      final errors = <String>[];
      final previousOnError = FlutterError.onError;
      FlutterError.onError = (details) {
        errors.add(details.toString());
        previousOnError?.call(details);
      };
      addTearDown(() => FlutterError.onError = previousOnError);

      for (final label in const ['Mapa de saúde', 'Previsões', 'Municípios', 'Planejamento', 'Dados e indicadores']) {
        errors.clear();
        await tester.tap(find.byIcon(Icons.menu));
        await tester.pumpAndSettle();
        await tester.tap(find.text(label).last);
        await tester.pumpAndSettle();
        expect(errors, isEmpty, reason: 'Layout error on $label:\n${errors.join('\n')}');
        expect(tester.takeException(), isNull, reason: 'Exception on $label');
      }

      // Open AgentDrawer on mobile
      await tester.tap(find.byKey(const Key('open_agent_drawer_button')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('agent_input_field')), findsOneWidget);
      expect(tester.takeException(), isNull);
    });

    testWidgets('AgentDrawer hides model badge completely when live LLM API is active', (tester) async {
      tester.view.physicalSize = const Size(1440, 1080);
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.reset);

      final fakeApi = FakeSauruApiClient()..agentMode = 'llm';
      await tester.pumpWidget(SauruApp(apiClient: fakeApi));
      await tester.pumpAndSettle();

      await tester.tap(find.byKey(const Key('login_submit_button')));
      await tester.pumpAndSettle();

      await tester.tap(find.byKey(const Key('open_agent_drawer_button')));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('agent_local_mode_badge')), findsNothing);
      expect(find.textContaining('Modo local'), findsNothing);
      expect(find.textContaining('LLM ao vivo'), findsNothing);

      await tester.enterText(find.byKey(const Key('agent_input_field')), 'Qual município com maior lotação?');
      await tester.tap(find.byKey(const Key('agent_send_button')));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('agent_local_mode_badge')), findsNothing);
      expect(find.textContaining('Modo local'), findsNothing);
      expect(find.textContaining('LLM ao vivo'), findsNothing);
    });
  });
}

/// Deterministic stateful fake client reflecting real SC CIR 42008 data for widget tests.
class FakeSauruApiClient implements SauruApiClient {
  @override
  String? token;

  @override
  VoidCallback? onUnauthorized;

  int camposNovosOccupied = 9;
  int joacabaOccupied = 26;
  int approvedDecisionsCount = 0;
  int lastSimulatedBeds = 0;
  int overviewCalls = 0;
  final monthsByScope = <(String, String), List<String>>{};
  final overviewQueries = <(String, String?, String?)>[];
  int receiversCalls = 0;
  int decisionsQueryCalls = 0;
  int simulateCalls = 0;
  int createdUsersCount = 0;
  int? lastStatusUpdateUserId;
  bool? lastStatusUpdateActive;
  int? lastSavedPermissionsUserId;
  UserPermissions? lastSavedPermissions;
  int copyCalls = 0;
  bool? lastCopyMerge;
  int bulkCalls = 0;
  bool? lastBulkGrant;
  String agentMode = 'local_fallback';
  AgentConversationContext? lastAgentConversationContext;
  final List<TransferDecisionRecord> decisions = [];

  int _activeUserId = 1;
  int _nextUserId = 5;

  final List<_FakeUserRecord> _users = [
    _FakeUserRecord(
      id: 1,
      login: 'gestor.regional',
      name: 'Gestor Regional SC',
      email: 'gestor@saude.sc.gov.br',
      role: UserRoles.regionalManager,
      defaultRegionCode: '42008',
      active: true,
      modules: [
        for (final region in const ['42008', '42007'])
          for (final mod in AppModules.allIds) ModulePermissionInput(healthRegionId: region, moduleId: mod),
      ],
      functions: List<int>.of(AppFunctions.allIds),
    ),
    _FakeUserRecord(
      id: 2,
      login: 'usuario.padrao',
      name: 'Usuário Padrão Meio Oeste',
      email: 'usuario@saude.sc.gov.br',
      role: UserRoles.standardUser,
      defaultRegionCode: '42008',
      active: true,
      modules: [
        const ModulePermissionInput(healthRegionId: '42008', moduleId: AppModules.overview),
      ],
      functions: [],
    ),
    _FakeUserRecord(
      id: 3,
      login: 'planejador.simulacao',
      name: 'Planejador Simulação',
      email: 'planejador@saude.sc.gov.br',
      role: UserRoles.standardUser,
      defaultRegionCode: '42008',
      active: true,
      modules: [
        const ModulePermissionInput(healthRegionId: '42008', moduleId: AppModules.overview),
        const ModulePermissionInput(healthRegionId: '42008', moduleId: AppModules.planning),
      ],
      functions: [AppFunctions.runSimulation],
    ),
    _FakeUserRecord(
      id: 4,
      login: 'somente.dados',
      name: 'Auditor Somente Dados',
      email: 'dados@saude.sc.gov.br',
      role: UserRoles.standardUser,
      defaultRegionCode: '42008',
      active: true,
      modules: [
        const ModulePermissionInput(healthRegionId: '42008', moduleId: AppModules.data),
      ],
      functions: [],
    ),
  ];

  _FakeUserRecord get _currentUser => _users.firstWhere((u) => u.id == _activeUserId);

  List<UserModuleGrant> _grantsFor(_FakeUserRecord u) {
    final catalogById = {for (final m in _catalogModules) m.id: m};
    return [
      for (final m in u.modules)
        UserModuleGrant(
          healthRegionId: m.healthRegionId,
          moduleId: m.moduleId,
          moduleCode: catalogById[m.moduleId]?.code ?? 'module_${m.moduleId}',
          moduleName: catalogById[m.moduleId]?.description ?? AppModules.label(m.moduleId),
          inMenu: catalogById[m.moduleId]?.inMenu ?? true,
          displayOrder: catalogById[m.moduleId]?.displayOrder ?? m.moduleId,
        ),
    ];
  }

  static const List<ModuleCatalogItem> _catalogModules = [
    ModuleCatalogItem(id: 1, code: 'overview', description: 'Visão geral', groupName: 'Monitoramento', displayOrder: 1, inMenu: true),
    ModuleCatalogItem(id: 2, code: 'map', description: 'Mapa de saúde', groupName: 'Monitoramento', displayOrder: 2, inMenu: true),
    ModuleCatalogItem(id: 3, code: 'forecasts', description: 'Previsões', groupName: 'Análise', displayOrder: 3, inMenu: true),
    ModuleCatalogItem(id: 4, code: 'cities', description: 'Municípios', groupName: 'Análise', displayOrder: 4, inMenu: true),
    ModuleCatalogItem(id: 5, code: 'planning', description: 'Planejamento', groupName: 'Operação', displayOrder: 5, inMenu: true),
    ModuleCatalogItem(id: 6, code: 'data', description: 'Dados e indicadores', groupName: 'Governança', displayOrder: 6, inMenu: true),
    ModuleCatalogItem(id: 10, code: 'users', description: 'Usuários e permissões', groupName: 'Administração', displayOrder: 10, inMenu: false),
  ];

  static const List<FunctionCatalogItem> _catalogFunctions = [
    FunctionCatalogItem(id: 1, moduleId: 5, code: 'simulation.run', description: 'Simular transferência ("E se?")', detail: 'Permite simular remanejamentos preventivos.'),
    FunctionCatalogItem(id: 2, moduleId: 5, code: 'transfer.approve', description: 'Aprovar transferência preventiva', detail: 'Registra aprovação conforme RN-09.'),
    FunctionCatalogItem(id: 3, moduleId: 5, code: 'transfer.reject', description: 'Recusar sugestão de transferência', detail: 'Registra recusa conforme RN-09.'),
    FunctionCatalogItem(id: 4, moduleId: 6, code: 'transfer.history', description: 'Consultar histórico de decisões', detail: 'Exibe decisões registradas.'),
    FunctionCatalogItem(id: 5, moduleId: 1, code: 'agent.chat', description: 'Consultar Assistente IA', detail: 'Libera o painel Assistente IA.'),
    FunctionCatalogItem(id: 6, moduleId: 5, code: 'demo.reset', description: 'Resetar cenário da demonstração', detail: 'Restaura o cenário demonstrativo.'),
    FunctionCatalogItem(id: 7, moduleId: 10, code: 'permissions.manage', description: 'Gerenciar permissões (editar/copiar/massa)', detail: 'Edita, copia e aplica permissões em massa.'),
  ];

  static const List<HealthRegionOption> _catalogRegions = [
    HealthRegionOption(code: '42008', name: 'Meio Oeste', macroRegionName: 'MEIO OESTE'),
    HealthRegionOption(code: '42007', name: 'Grande Florianópolis', macroRegionName: 'GRANDE FLORIANÓPOLIS'),
  ];

  BedOccupancyIndicator _indicator(int occupied, int total, {bool simulated = false}) {
    final safeOcc = occupied.clamp(0, total);
    final rate = double.parse((safeOcc * 100.0 / total).toStringAsFixed(1));
    final status = rate > 85.0
        ? OccupancyStatuses.critical
        : rate >= 75.0
            ? OccupancyStatuses.attention
            : OccupancyStatuses.normal;
    return BedOccupancyIndicator(
      bedType: BedTypes.adultIcu,
      occupancyRate: rate,
      totalBeds: total,
      occupiedBeds: safeOcc,
      availableBeds: total - safeOcc,
      status: status,
      source: simulated ? 'Simulação SAURU (CNES + SIH/SUS)' : 'CNES + SIH/SUS',
      simulated: simulated,
    );
  }

  @override
  Future<LoginResult> login(String login, String password) async {
    final normalized = login.trim().toLowerCase();
    final matches = _users.where(
      (u) => (u.login.toLowerCase() == normalized || u.email.toLowerCase() == normalized) && u.active,
    );
    if (matches.isEmpty || password != 'Sauru@2026') {
      throw const ApiException(401, 'Credenciais inválidas.');
    }
    final user = matches.first;
    _activeUserId = user.id;
    token = 'fake-jwt-token-${user.id}';
    return LoginResult(
      token: token!,
      expiresAt: DateTime.utc(2026, 12, 10),
      name: user.name,
      email: user.email,
      role: user.role,
      defaultRegionCode: user.defaultRegionCode,
      permissions: _grantsFor(user),
      functions: List<int>.of(user.functions),
    );
  }

  @override
  Future<void> logout() async {
    token = null;
  }

  @override
  Future<ManagerProfile> getMe() async {
    final u = _currentUser;
    return ManagerProfile(
      id: u.id,
      login: u.login,
      name: u.name,
      email: u.email,
      role: u.role,
      defaultRegionCode: u.defaultRegionCode,
      permissions: _grantsFor(u),
      functions: List<int>.of(u.functions),
    );
  }

  @override
  Future<List<RegionSummary>> getRegions({String? bedType, String? month}) async {
    final allowed = _currentUser.modules.map((m) => m.healthRegionId).toSet();
    const allRegions = [
      RegionSummary(
        regionId: '42008',
        name: 'Meio Oeste',
        macroRegionName: 'MEIO OESTE',
        totalMunicipalities: 13,
        totalHospitalsWithBeds: 3,
      ),
      RegionSummary(
        regionId: '42007',
        name: 'Grande Florianópolis',
        macroRegionName: 'GRANDE FLORIANÓPOLIS',
        totalMunicipalities: 22,
        totalHospitalsWithBeds: 8,
      ),
    ];
    return allRegions.where((r) => allowed.contains(r.regionId)).toList();
  }

  @override
  Future<List<String>> getAvailableMonths(String regionCode, {required String bedType}) async =>
    monthsByScope[(regionCode, bedType)] ?? const ['2026-06'];

  @override
  Future<RegionalOverview> getRegionalOverview(String regionCode, {String? bedType, String? month}) async {
    overviewCalls++;
    overviewQueries.add((regionCode, bedType, month));
    final now = DateTime.utc(2026, 7, 1, 12, 0);
    final cnNow = _indicator(camposNovosOccupied, 10, simulated: approvedDecisionsCount > 0);
    final cnForecast = _indicator((camposNovosOccupied + 1).clamp(0, 10), 10, simulated: true);
    final joaNow = _indicator(joacabaOccupied, 40, simulated: approvedDecisionsCount > 0);
    final joaForecast = _indicator((joacabaOccupied + 1).clamp(0, 40), 40, simulated: true);

    final alerts = <OverloadAlert>[
      if (cnNow.occupancyRate > 85.0 || cnForecast.occupancyRate > 85.0)
        OverloadAlert(
          alertId: '420360-uti_adulto-2026-06',
          municipalityId: '420360',
          ibgeCode: '420360',
          municipalityName: 'Campos Novos',
          hospitalCnes: '2379767',
          hospitalName: 'FUNDACAO HOSPITALAR DR JOSE ATHANAZIO',
          bedType: BedTypes.adultIcu,
          reason: 'Ocupação atual de ${cnNow.occupancyRate.toStringAsFixed(1).replaceAll('.', ',')}% acima do limite crítico de 85,0%.',
          currentIndicator: cnNow,
          forecast7dIndicator: cnForecast,
          forecastAdmissions7d: 97,
          calculatedAt: now,
          source: 'CNES + SIH/SUS',
          simulated: approvedDecisionsCount > 0,
        ),
    ];

    final totalOcc = camposNovosOccupied + joacabaOccupied;
    final regionRate = double.parse((totalOcc * 100.0 / 50).toStringAsFixed(1));

    return RegionalOverview(
      region: const RegionSummary(
        regionId: '42008',
        name: 'Meio Oeste',
        macroRegionName: 'MEIO OESTE',
        totalMunicipalities: 13,
        totalHospitalsWithBeds: 3,
      ),
      bedType: bedType ?? BedTypes.adultIcu,
      referenceMonth: month ?? '2026-06',
      updatedAt: now,
      kpis: RegionalKpis(
        occupancyRate: regionRate,
        totalBeds: 50,
        occupiedBeds: totalOcc,
        availableBeds: 50 - totalOcc,
        municipalitiesAtRisk: alerts.length,
        totalMunicipalities: 13,
        activeAlerts: alerts.length,
        criticalAlerts: alerts.length,
        monthlyAdmissions: 1824,
        occupancyDeltaPp: 4.2,
      ),
      alerts: alerts,
      municipalities: [
        MunicipalitySummary(
          municipalityId: '420360',
          ibgeCode: '420360',
          ibge7Code: '4203600',
          name: 'Campos Novos',
          healthRegionId: '42008',
          healthRegionName: 'Meio Oeste',
          macroRegionName: 'MEIO OESTE',
          latitude: -27.399,
          longitude: -51.224,
          hospitalCnes: '2379767',
          hospitalName: 'FUNDACAO HOSPITALAR DR JOSE ATHANAZIO',
          hospitals: [
            HospitalSummary(
              cnes: '2379767',
              name: 'FUNDACAO HOSPITALAR DR JOSE ATHANAZIO',
              currentIndicator: cnNow,
            ),
          ],
          currentIndicator: cnNow,
          forecast7dIndicator: cnForecast,
          trendPercent: 6.1,
          population: 36932,
          monthlyAdmissions: 439,
          source: 'CNES + SIH/SUS + IBGE',
          simulated: approvedDecisionsCount > 0,
        ),
        MunicipalitySummary(
          municipalityId: '420900',
          ibgeCode: '420900',
          ibge7Code: '4209003',
          name: 'Joaçaba',
          healthRegionId: '42008',
          healthRegionName: 'Meio Oeste',
          macroRegionName: 'MEIO OESTE',
          latitude: -27.174,
          longitude: -51.507,
          hospitalCnes: '2560771',
          hospitalName: 'HOSPITAL UNIVERSITARIO SANTA TEREZINHA',
          hospitals: [
            HospitalSummary(
              cnes: '2560771',
              name: 'HOSPITAL UNIVERSITARIO SANTA TEREZINHA',
              currentIndicator: joaNow,
            ),
          ],
          currentIndicator: joaNow,
          forecast7dIndicator: joaForecast,
          trendPercent: 2.3,
          population: 30146,
          monthlyAdmissions: 1385,
          source: 'CNES + SIH/SUS + IBGE',
          simulated: approvedDecisionsCount > 0,
        ),
      ],
      capacitySeries: const [
        CapacitySeriesPoint(month: '2026-04', label: 'Abr/26', admissionDemand: 1620, susBeds: 50, occupancyRate: 64.0),
        CapacitySeriesPoint(month: '2026-05', label: 'Mai/26', admissionDemand: 1710, susBeds: 50, occupancyRate: 66.0),
        CapacitySeriesPoint(month: '2026-06', label: 'Jun/26', admissionDemand: 1824, susBeds: 50, occupancyRate: 70.0),
      ],
      territoryMap: [
        MacroTerritoryStatus(
          hub: 'Lages',
          macroRegion: 'Meio Oeste e Serra',
          occupancyRate: cnNow.occupancyRate,
          status: cnNow.status,
          totalBeds: 50,
          occupiedBeds: totalOcc,
          primaryRegionId: '42008',
        ),
        const MacroTerritoryStatus(
          hub: 'Florianópolis',
          macroRegion: 'Grande Florianópolis',
          occupancyRate: 68.0,
          status: OccupancyStatuses.normal,
          totalBeds: 120,
          occupiedBeds: 82,
          primaryRegionId: '42007',
        ),
      ],
      source: 'CNES + SIH/SUS + IBGE',
      simulated: approvedDecisionsCount > 0,
    );
  }

  @override
  Future<MunicipalityForecast> getMunicipalityForecast(
    String regionCode, {
    String? municipalityId,
    String? bedType,
    String? month,
  }) async {
    final now = DateTime.utc(2026, 7, 1, 12, 0);
    final cnNow = _indicator(camposNovosOccupied, 10);
    final cnForecast = _indicator((camposNovosOccupied + 1).clamp(0, 10), 10, simulated: true);
    final referenceMonth = month ?? '2026-06';
    final reference = DateTime.parse('$referenceMonth-01T00:00:00Z');
    final nextMonth = DateTime.utc(reference.year, reference.month + 1);
    final nextMonthEnd = DateTime.utc(nextMonth.year, nextMonth.month + 1, 0);
    final capacity = nextMonthEnd.day * 10;
    final demand = capacity + 40;
    return MunicipalityForecast(
      municipalityId: '420360',
      municipalityName: 'Campos Novos',
      hospitalCnes: '2379767',
      hospitalName: 'FUNDACAO HOSPITALAR DR JOSE ATHANAZIO',
      healthRegionId: '42008',
      healthRegionName: 'Meio Oeste',
      bedType: bedType ?? BedTypes.adultIcu,
      referenceMonth: referenceMonth,
      calculatedAt: now,
      currentMonthAdmissions: 439,
      forecastAdmissions7d: 97,
      trendPercent: 6.1,
      currentIndicator: cnNow,
      forecast7dIndicator: cnForecast,
      observedSeries: const [
        ForecastPoint(label: 'Abr/26', value: 84, min: 84, max: 84, projected: false),
        ForecastPoint(label: 'Mai/26', value: 90, min: 90, max: 90, projected: false),
        ForecastPoint(label: 'Jun/26', value: 95, min: 95, max: 95, projected: false),
      ],
      projectedSeries: const [
        ForecastPoint(label: '+7d', value: 97, min: 88, max: 106, projected: true),
        ForecastPoint(label: '+14d', value: 101, min: 90, max: 112, projected: true),
      ],
      exceedsCriticalLimit: cnNow.occupancyRate > 85.0,
      earlyWarningMessage: 'Sinal crítico em Campos Novos: ocupação atual acima do limite seguro de 85,0%.',
      operationalOpportunityMessage: 'Receptor apto na região Meio Oeste: Joaçaba (37,5 km, folga segura de até 7 leitos).',
      bedDayForecast: BedDayForecast(
        windowStart: nextMonth,
        windowEnd: nextMonthEnd,
        granularity: 'mensal',
        capacityReferenceMonth: referenceMonth,
        referenceBeds: 10,
        demandBedDays: demand,
        capacityBedDays: capacity,
        marginBedDays: 0,
        deficitBedDays: 40,
        pressurePercent: 100.0 * demand / capacity,
        status: OccupancyStatuses.critical,
        seasonalMonths: 2,
      ),
      source: 'SIH/SUS + CNES',
      simulated: true,
    );
  }

  @override
  Future<MunicipalityDetail> getMunicipalityDetail(String ibge6, {String? bedType, String? month}) async {
    final overview = await getRegionalOverview('42008', bedType: bedType, month: month);
    final mun = overview.municipalities.firstWhere(
      (m) => m.municipalityId == ibge6,
      orElse: () => overview.municipalities.first,
    );
    return MunicipalityDetail(
      municipality: mun,
      adultIcuIndicator: mun.currentIndicator,
      clinicalIndicator: _indicator(16, 28),
      demandComposition: const [
        DemandCompositionItem(chapter: 'X', description: 'Doenças do aparelho respiratório', admissions: 142, sharePercent: 32.3),
        DemandCompositionItem(chapter: 'IX', description: 'Doenças do aparelho circulatório', admissions: 96, sharePercent: 21.9),
      ],
      inboundFlowMonth: 218,
      outboundFlowMonth: 112,
      forecastAdmissions7d: 97,
      calculatedAt: DateTime.utc(2026, 7, 1, 12, 0),
      source: 'CNES + SIH/SUS + IBGE',
      simulated: mun.simulated,
    );
  }

  BedDayForecast _planningProjection(String month, BedOccupancyIndicator indicator) {
    final reference = DateTime.parse('$month-01T00:00:00Z');
    final start = DateTime.utc(reference.year, reference.month + 1);
    final end = DateTime.utc(start.year, start.month + 1, 0);
    return BedDayForecast(
      windowStart: start,
      windowEnd: end,
      granularity: 'mensal',
      capacityReferenceMonth: month,
      referenceBeds: indicator.totalBeds,
      demandBedDays: indicator.occupiedBeds * end.day,
      capacityBedDays: indicator.totalBeds * end.day,
      marginBedDays: indicator.availableBeds * end.day,
      deficitBedDays: 0,
      pressurePercent: indicator.occupancyRate,
      status: indicator.status,
      seasonalMonths: 0,
    );
  }

  @override
  Future<List<ReceiverMunicipality>> getReceivers(String ibge6, {String? bedType, String? month}) async {
    receiversCalls++;
    final joaInd = _indicator(joacabaOccupied, 40, simulated: approvedDecisionsCount > 0);
    return [
      ReceiverMunicipality(
        municipalityId: '420900',
        ibgeCode: '420900',
        municipalityName: 'Joaçaba',
        hospitalCnes: '2560771',
        hospitalName: 'HOSPITAL UNIVERSITARIO SANTA TEREZINHA',
        distanceKm: 37.5,
        historicalMonthlyFlow: 0,
        currentIndicator: joaInd,
        safeReceptionCapacity: (33 - joacabaOccupied).clamp(0, 40),
        source: 'CNES + SIH/SUS + IBGE',
        simulated: approvedDecisionsCount > 0,
        projectedDemand: _planningProjection(month ?? '2026-06', joaInd),
        hasFlowHistory: false,
        rankingReason: 'Sem histórico de fluxo da origem para o destino.',
      ),
    ];
  }

  @override
  Future<TransferSimulation> simulateTransfer({
    required String originId,
    required String destinationId,
    required String bedType,
    required int bedCount,
    String? referenceMonth,
  }) async {
    simulateCalls++;
    lastSimulatedBeds = bedCount;
    final originBefore = _indicator(camposNovosOccupied, 10, simulated: approvedDecisionsCount > 0);
    final destBefore = _indicator(joacabaOccupied, 40, simulated: approvedDecisionsCount > 0);
    final originAfter = _indicator(camposNovosOccupied - bedCount, 10, simulated: true);
    final destAfter = _indicator(joacabaOccupied + bedCount, 40, simulated: true);
    final feasible = bedCount > 0 && bedCount <= originBefore.occupiedBeds && destAfter.occupancyRate < 85.0;
    final month = referenceMonth ?? '2026-06';
    final originProjection = _planningProjection(month, originBefore);

    return TransferSimulation(
      feasible: feasible,
      blockReason: feasible
          ? null
          : 'Transferência bloqueada (RN-08): o município de destino atingiria ${destAfter.occupancyRate.toStringAsFixed(1).replaceAll('.', ',')}% de ocupação (>= 85,0%).',
      originId: originId,
      originName: 'Campos Novos',
      destinationId: destinationId,
      destinationName: 'Joaçaba',
      bedType: bedType,
      referenceMonth: referenceMonth ?? '2026-06',
      bedCount: bedCount,
      distanceKm: 37.5,
      originBefore: originBefore,
      originAfter: originAfter,
      destinationBefore: destBefore,
      destinationAfter: destAfter,
      rationale: feasible
          ? 'Transferência viável (simulação): Campos Novos reduz de ${originBefore.occupancyRate.toStringAsFixed(1).replaceAll('.', ',')}% para ${originAfter.occupancyRate.toStringAsFixed(1).replaceAll('.', ',')}%, mantendo Joaçaba abaixo de 85,0%.'
          : 'Transferência bloqueada (RN-08): destino atingiria ou ultrapassaria 85,0%.',
      source: 'Simulação SAURU (CNES + SIH/SUS)',
      simulated: true,
      projectedWindow: TransferWindow(
        transferredBedDays: bedCount * originProjection.windowDays,
        originBefore: originProjection,
        originAfter: _planningProjection(month, originAfter),
        destinationBefore: _planningProjection(month, destBefore),
        destinationAfter: _planningProjection(month, destAfter),
        originLeavesCritical: originBefore.occupancyRate > 85.0 && originAfter.occupancyRate <= 85.0,
        destinationBelowLimit: destAfter.occupancyRate < 85.0,
      ),
    );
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
    final sim = await simulateTransfer(
      originId: originId,
      destinationId: destinationId,
      bedType: bedType,
      bedCount: bedCount,
      referenceMonth: referenceMonth,
    );

    if (decision == 'approved') {
      if (!sim.feasible) {
        throw ApiException(422, sim.blockReason ?? 'Transferência bloqueada pela RN-08.');
      }
      camposNovosOccupied = (camposNovosOccupied - bedCount).clamp(0, 10);
      joacabaOccupied = (joacabaOccupied + bedCount).clamp(0, 40);
      approvedDecisionsCount++;
    }

    final record = TransferDecisionRecord(
      id: decisions.length + 1,
      healthRegionId: '42008',
      referenceMonth: referenceMonth ?? '2026-06',
      bedType: bedType,
      originId: originId,
      originName: 'Campos Novos',
      originCnes: '2379767',
      destinationId: destinationId,
      destinationName: 'Joaçaba',
      destinationCnes: '2560771',
      bedCount: bedCount,
      status: decision,
      originRateBefore: sim.originBefore.occupancyRate,
      originRateAfter: decision == 'approved' ? sim.originAfter.occupancyRate : sim.originBefore.occupancyRate,
      destinationRateBefore: sim.destinationBefore.occupancyRate,
      destinationRateAfter: decision == 'approved' ? sim.destinationAfter.occupancyRate : sim.destinationBefore.occupancyRate,
      distanceKm: 37.5,
      decidedAt: DateTime.utc(2026, 7, 1, 12, 30),
      note: note,
      simulated: true,
    );
    decisions.insert(0, record);
    return record;
  }

  @override
  Future<List<TransferDecisionRecord>> getTransferDecisions({String? regionId}) async {
    decisionsQueryCalls++;
    return List.of(decisions);
  }

  @override
  Future<DemoResetResult> resetDemo() async {
    final removed = decisions.length;
    camposNovosOccupied = 9;
    joacabaOccupied = 26;
    approvedDecisionsCount = 0;
    decisions.clear();
    return DemoResetResult(
      reset: true,
      removedDecisions: removed,
      message: 'Cenário demonstrativo restaurado com sucesso.',
    );
  }

  @override
  Future<DataGovernance> getDataGovernance({String? month, String? regionId, String? bedType}) async => DataGovernance(
        sources: const [
          DataSourceItem(
            source: 'CNES',
            dataset: 'Leitos mensais SUS (SC)',
            period: '2018-01 a 2026-10',
            completeness: '100%',
            kind: 'Oficial agregado',
            status: 'Carregado',
            recordCount: 150000,
          ),
          DataSourceItem(
            source: 'SIH/SUS',
            dataset: 'Internações mensais agregadas (SC)',
            period: '2018-01 a 2026-09',
            completeness: '100%',
            kind: 'Oficial agregado',
            status: 'Carregado',
            recordCount: 420000,
          ),
          DataSourceItem(
            source: 'IBGE',
            dataset: 'Municípios, malha CIR e distâncias',
            period: '2024',
            completeness: '100%',
            kind: 'Oficial agregado',
            status: 'Carregado',
            recordCount: 87025,
          ),
        ],
        totalLoadedRecords: 901942,
        lastLoadedAt: DateTime.utc(2026, 7, 1, 10, 0),
        referenceMonth: month ?? '2026-06',
        recentDecisions: List.of(decisions),
        transparencyNotice: 'Dados agregados oficiais (CNES, SIH/SUS, IBGE), sem identificação de pacientes (RN-10).',
      );

  @override
  Future<AgentStatus> getAgentStatus() async => AgentStatus(
        mode: agentMode,
        llmConfigured: agentMode == 'llm',
      );

  @override
  Future<AgentChatResult> sendAgentMessage({
    required String message,
    String? regionId,
    String? referenceMonth,
    String? bedType,
    String? originMunicipalityId,
    AgentConversationContext? conversationContext,
  }) async {
    lastAgentConversationContext = conversationContext;
    return AgentChatResult(
      reply: 'Recomendo transferir 3 leitos de UTI Adulto de Campos Novos para Joaçaba (37,5 km), mantendo o destino abaixo de 85,0%.',
      mode: agentMode,
      toolsExecuted: const [
        AgentToolTrace(
          tool: 'consultar_previsao_regional',
          argumentsJson: '{"regiao_id":"42008","mes_referencia":"2026-06"}',
          summary: 'Campos Novos identificado como ponto prioritário na CIR 42008.',
        ),
        AgentToolTrace(
          tool: 'buscar_municipios_receptores',
          argumentsJson: '{"municipio_origem_id":"420360","tipo_leito":"uti_adulto"}',
          summary: 'Joaçaba disponível a 37,5 km em faixa Normal.',
        ),
        AgentToolTrace(
          tool: 'simular_transferencia',
          argumentsJson: '{"origem_id":"420360","destino_id":"420900","tipo_leito":"uti_adulto","qtd_leitos":3}',
          summary: 'Simulação segura confirmada (< 85%).',
        ),
      ],
      suggestedAction: AgentSuggestedAction(
        originId: '420360',
        originName: 'Campos Novos',
        destinationId: '420900',
        destinationName: 'Joaçaba',
        bedType: BedTypes.adultIcu,
        bedCount: 3,
        referenceMonth: '2026-06',
        regionId: '42008',
      ),
      guardrailApplied: false,
      followUpSuggestions: ['E se forem 4 leitos?', 'E nos leitos clínicos?'],
      conversationContext: AgentConversationContext(
        lastIntent: 'RecommendTransfer',
        lastRegionId: '42008',
        lastOriginId: '420360',
        lastDestinationId: '420900',
        lastBedType: BedTypes.adultIcu,
        lastBedCount: 3,
        lastReferenceMonth: '2026-06',
        lastReceiverIds: ['420900'],
      ),
    );
  }

  @override
  Future<List<UserSummary>> listUsers() async => [
        for (final u in _users)
          UserSummary(
            id: u.id,
            login: u.login,
            name: u.name,
            email: u.email,
            role: u.role,
            defaultRegionCode: u.defaultRegionCode,
            active: u.active,
            moduleCount: u.modules.length,
            functionCount: u.functions.length,
            createdAt: DateTime.utc(2026, 6, 1),
          ),
      ];

  @override
  Future<UserDetail> getUserDetail(int userId) async {
    final u = _users.firstWhere((item) => item.id == userId);
    return UserDetail(
      id: u.id,
      login: u.login,
      name: u.name,
      email: u.email,
      role: u.role,
      defaultRegionCode: u.defaultRegionCode,
      active: u.active,
      createdAt: DateTime.utc(2026, 6, 1),
      modules: List.of(u.modules),
      functions: List.of(u.functions),
    );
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
    final created = _FakeUserRecord(
      id: _nextUserId++,
      login: login,
      name: name,
      email: email,
      role: role,
      defaultRegionCode: defaultRegionCode ?? '42008',
      active: true,
      modules: List.of(modules ?? const []),
      functions: List.of(functions ?? const []),
    );
    _users.add(created);
    createdUsersCount++;
    return getUserDetail(created.id);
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
    final u = _users.firstWhere((item) => item.id == userId);
    u.name = name;
    u.login = login;
    u.email = email;
    u.role = role;
    if (defaultRegionCode != null) u.defaultRegionCode = defaultRegionCode;
    if (modules != null) u.modules = List.of(modules);
    if (functions != null) u.functions = List.of(functions);
  }

  @override
  Future<void> updateUserStatus(int userId, bool active) async {
    lastStatusUpdateUserId = userId;
    lastStatusUpdateActive = active;
    final u = _users.firstWhere((item) => item.id == userId);
    u.active = active;
  }

  @override
  Future<PermissionsCatalog> getPermissionsCatalog() async => const PermissionsCatalog(
        modules: _catalogModules,
        functions: _catalogFunctions,
        regions: _catalogRegions,
        managedRegionCodes: ['42008', '42007'],
      );

  @override
  Future<UserPermissions> getUserPermissions(int userId) async {
    final u = _users.firstWhere((item) => item.id == userId);
    return UserPermissions(modules: List.of(u.modules), functions: List.of(u.functions));
  }

  @override
  Future<void> saveUserPermissions(int userId, UserPermissions permissions) async {
    lastSavedPermissionsUserId = userId;
    lastSavedPermissions = permissions;
    final u = _users.firstWhere((item) => item.id == userId);
    u.modules = List.of(permissions.modules);
    u.functions = List.of(permissions.functions);
  }

  @override
  Future<void> copyPermissions({
    required int sourceUserId,
    required List<int> targetUserIds,
    bool merge = false,
  }) async {
    copyCalls++;
    lastCopyMerge = merge;
    final source = _users.firstWhere((u) => u.id == sourceUserId);
    for (final targetId in targetUserIds) {
      final target = _users.firstWhere((u) => u.id == targetId);
      if (merge) {
        target.modules = {...target.modules, ...source.modules}.toList();
        target.functions = {...target.functions, ...source.functions}.toList();
      } else {
        target.modules = List.of(source.modules);
        target.functions = List.of(source.functions);
      }
    }
  }

  @override
  Future<void> applyBulkPermissions({
    required List<int> userIds,
    required List<int> moduleIds,
    required List<String> healthRegionCodes,
    required List<int> functionIds,
    required bool grant,
  }) async {
    bulkCalls++;
    lastBulkGrant = grant;
    final pairs = {
      for (final m in moduleIds)
        for (final r in healthRegionCodes) ModulePermissionInput(healthRegionId: r, moduleId: m),
    };
    for (final id in userIds) {
      final u = _users.firstWhere((item) => item.id == id);
      if (grant) {
        u.modules = {...u.modules, ...pairs}.toList();
        u.functions = {...u.functions, ...functionIds}.toList();
      } else {
        u.modules = u.modules.where((m) => !pairs.contains(m)).toList();
        u.functions = u.functions.where((f) => !functionIds.contains(f)).toList();
      }
    }
  }
}

class _DelayedMonthApiClient extends FakeSauruApiClient {
  final pendingMonths = <(String, String), Completer<List<String>>>{};

  @override
  Future<List<String>> getAvailableMonths(String regionCode, {required String bedType}) =>
    pendingMonths.remove((regionCode, bedType))?.future ??
    super.getAvailableMonths(regionCode, bedType: bedType);
}

class _DelayedSimulationApiClient extends FakeSauruApiClient {
  final pendingSimulations = <int, Completer<void>>{};

  @override
  Future<TransferSimulation> simulateTransfer({
    required String originId,
    required String destinationId,
    required String bedType,
    required int bedCount,
    String? referenceMonth,
  }) async {
    final pending = pendingSimulations.remove(bedCount);
    final result = await super.simulateTransfer(
      originId: originId,
      destinationId: destinationId,
      bedType: bedType,
      bedCount: bedCount,
      referenceMonth: referenceMonth,
    );
    if (pending != null) await pending.future;
    return result;
  }
}

class _FakeUserRecord {
  final int id;
  String login;
  String name;
  String email;
  String role;
  String defaultRegionCode;
  bool active;
  List<ModulePermissionInput> modules;
  List<int> functions;

  _FakeUserRecord({
    required this.id,
    required this.login,
    required this.name,
    required this.email,
    required this.role,
    required this.defaultRegionCode,
    required this.active,
    required this.modules,
    required this.functions,
  });
}
