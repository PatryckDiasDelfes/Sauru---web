-- SAURU — Granular Permissions, Health Regions Catalog, Standard User & Audit Log (idempotent)
-- Never modifies 01-schema.sql or 02-seed-manager.sql (SHA-256 validated by SchemaMigrator).

SET search_path TO sauru, public;

-- ============================================================================
-- Official Santa Catarina Health Regions (17 CIRs)
-- ============================================================================

CREATE TABLE IF NOT EXISTS sauru.health_region (
    code              CHAR(5)      PRIMARY KEY,
    name              VARCHAR(120) NOT NULL,
    macro_region_name VARCHAR(120) NOT NULL,
    active            BOOLEAN      NOT NULL DEFAULT TRUE
);

INSERT INTO sauru.health_region (code, name, macro_region_name, active) VALUES
    ('42001', 'Extremo Oeste',              'GRANDE OESTE',              TRUE),
    ('42002', 'Oeste',                      'GRANDE OESTE',              TRUE),
    ('42003', 'Xanxerê',                    'GRANDE OESTE',              TRUE),
    ('42004', 'Alto Vale do Itajaí',        'VALE DO ITAJAI',            TRUE),
    ('42005', 'Foz do Rio Itajaí',          'FOZ DO RIO ITAJAI',         TRUE),
    ('42006', 'Médio Vale do Itajaí',       'VALE DO ITAJAI',            TRUE),
    ('42007', 'Grande Florianópolis',       'GRANDE FLORIANOPOLIS',      TRUE),
    ('42008', 'Meio Oeste',                 'MEIO OESTE',                TRUE),
    ('42009', 'Alto Vale do Rio do Peixe',  'MEIO OESTE',                TRUE),
    ('42010', 'Alto Uruguai Catarinense',   'MEIO OESTE',                TRUE),
    ('42011', 'Nordeste',                   'PLANALTO NORTE E NORDESTE', TRUE),
    ('42012', 'Planalto Norte',             'PLANALTO NORTE E NORDESTE', TRUE),
    ('42013', 'Serra Catarinense',          'SERRA CATARINENSE',         TRUE),
    ('42014', 'Extremo Sul Catarinense',    'SUL',                       TRUE),
    ('42015', 'Carbonífera',                'SUL',                       TRUE),
    ('42016', 'Laguna',                     'SUL',                       TRUE),
    ('42017', 'Vale do Itapocú',            'PLANALTO NORTE E NORDESTE', TRUE)
ON CONFLICT (code) DO NOTHING;

-- ============================================================================
-- Default Region Column on Manager Users
-- ============================================================================

ALTER TABLE sauru.manager_user
    ADD COLUMN IF NOT EXISTS default_region_code CHAR(5) NOT NULL DEFAULT '42008'
        REFERENCES sauru.health_region(code);

-- ============================================================================
-- Modules, Operational Functions, User Grants & Audit Log
-- ============================================================================

CREATE TABLE IF NOT EXISTS sauru.app_module (
    id            BIGINT       PRIMARY KEY,
    code          VARCHAR(60)  NOT NULL UNIQUE,
    description   VARCHAR(120) NOT NULL,
    group_name    VARCHAR(80)  NOT NULL,
    display_order INTEGER      NOT NULL DEFAULT 0,
    icon          VARCHAR(60)  NOT NULL DEFAULT '',
    in_menu       BOOLEAN      NOT NULL DEFAULT TRUE,
    active        BOOLEAN      NOT NULL DEFAULT TRUE
);

CREATE TABLE IF NOT EXISTS sauru.app_function (
    id            BIGINT       PRIMARY KEY,
    module_id     BIGINT       NOT NULL REFERENCES sauru.app_module(id),
    code          VARCHAR(80)  NOT NULL UNIQUE,
    description   VARCHAR(150) NOT NULL,
    detail        VARCHAR(300) NOT NULL DEFAULT '',
    display_order INTEGER      NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS sauru.user_module_permission (
    user_id            BIGINT  NOT NULL REFERENCES sauru.manager_user(id) ON DELETE CASCADE,
    health_region_code CHAR(5) NOT NULL REFERENCES sauru.health_region(code),
    module_id          BIGINT  NOT NULL REFERENCES sauru.app_module(id),
    PRIMARY KEY (user_id, health_region_code, module_id)
);

CREATE INDEX IF NOT EXISTS ix_sauru_user_module_permission_user_module
    ON sauru.user_module_permission (user_id, module_id);
CREATE INDEX IF NOT EXISTS ix_sauru_user_module_permission_region_module
    ON sauru.user_module_permission (health_region_code, module_id);

CREATE TABLE IF NOT EXISTS sauru.user_function_permission (
    user_id     BIGINT NOT NULL REFERENCES sauru.manager_user(id) ON DELETE CASCADE,
    function_id BIGINT NOT NULL REFERENCES sauru.app_function(id),
    PRIMARY KEY (user_id, function_id)
);

CREATE TABLE IF NOT EXISTS sauru.audit_log (
    id         BIGSERIAL    PRIMARY KEY,
    entity     VARCHAR(60)  NOT NULL,
    record_id  BIGINT       NOT NULL,
    action     VARCHAR(40)  NOT NULL,
    user_id    BIGINT       REFERENCES sauru.manager_user(id),
    details    TEXT,
    created_at TIMESTAMPTZ  NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_sauru_audit_log_entity_record
    ON sauru.audit_log (entity, record_id, id DESC);
CREATE INDEX IF NOT EXISTS ix_sauru_audit_log_created_at
    ON sauru.audit_log (created_at DESC);

-- ============================================================================
-- Seed Modules & Functions Catalog (mirrors PermissionsCatalog.cs)
-- ============================================================================

INSERT INTO sauru.app_module (id, code, description, group_name, display_order, icon, in_menu, active) VALUES
    (1,  'overview',  'Visão geral',           'Monitoramento', 1,  'dashboard',       TRUE,  TRUE),
    (2,  'map',       'Mapa de saúde',         'Monitoramento', 2,  'map',             TRUE,  TRUE),
    (3,  'forecasts', 'Previsões',             'Análise',       3,  'trending_up',     TRUE,  TRUE),
    (4,  'cities',    'Municípios',            'Análise',       4,  'location_city',   TRUE,  TRUE),
    (5,  'planning',  'Planejamento',          'Operação',      5,  'swap_horiz',      TRUE,  TRUE),
    (6,  'data',      'Dados e indicadores',   'Governança',    6,  'storage',         TRUE,  TRUE),
    (10, 'users',     'Usuários e permissões', 'Administração', 10, 'manage_accounts', FALSE, TRUE)
ON CONFLICT (id) DO NOTHING;

INSERT INTO sauru.app_function (id, module_id, code, description, detail, display_order) VALUES
    (1, 5,  'simulation.run',     'Simular transferência ("E se?")',            'Permite simular remanejamentos preventivos sem alterar a ocupação oficial.', 1),
    (2, 5,  'transfer.approve',   'Aprovar transferência preventiva',           'Registra aprovação de transferência e atualiza a ocupação conforme RN-09.',  2),
    (3, 5,  'transfer.reject',    'Recusar sugestão de transferência',          'Registra recusa de sugestão de remanejamento no histórico conforme RN-09.',  3),
    (4, 6,  'transfer.history',   'Consultar histórico de decisões',            'Permite visualizar o histórico de aprovações e recusas de transferência.',   4),
    (5, 1,  'agent.chat',         'Consultar Assistente IA',                    'Libera o uso do painel de Assistente IA para análise e recomendação.',       5),
    (6, 5,  'demo.reset',         'Resetar cenário da demonstração',            'Limpa decisões operacionais registradas e restaura o cenário base.',         6),
    (7, 10, 'permissions.manage', 'Gerenciar permissões (editar/copiar/massa)', 'Permite editar, copiar e aplicar permissões em massa para usuários.',        7)
ON CONFLICT (id) DO NOTHING;

-- ============================================================================
-- Seed Standard User & Initial Grants
-- ============================================================================

INSERT INTO sauru.manager_user (login, email, name, role, password_hash, default_region_code, active)
VALUES (
    'usuario.padrao',
    'usuario@saude.sc.gov.br',
    'Usuário Padrão',
    'StandardUser',
    'PBKDF2-SHA256$600000$S9brIkDJ5RZivxQeSfEKXg==$83t+4Zjqo0rDqKw3zUSAIdKOIh5u80/Q5hPrURQ0uAI=',
    '42008',
    TRUE
)
ON CONFLICT (login) DO NOTHING;

-- Regional Managers receive all 7 active modules across all 17 active CIRs and all 7 functions
INSERT INTO sauru.user_module_permission (user_id, health_region_code, module_id)
SELECT u.id, r.code, m.id
  FROM sauru.manager_user u
 CROSS JOIN sauru.health_region r
 CROSS JOIN sauru.app_module m
 WHERE u.role = 'RegionalManager'
   AND r.active = TRUE
   AND m.active = TRUE
ON CONFLICT DO NOTHING;

INSERT INTO sauru.user_function_permission (user_id, function_id)
SELECT u.id, f.id
  FROM sauru.manager_user u
 CROSS JOIN sauru.app_function f
 WHERE u.role = 'RegionalManager'
ON CONFLICT DO NOTHING;

-- Standard User starts with minimal access: module 1 (overview) in CIR 42008 only, no functions
INSERT INTO sauru.user_module_permission (user_id, health_region_code, module_id)
SELECT u.id, '42008', 1
  FROM sauru.manager_user u
 WHERE lower(u.login) = 'usuario.padrao'
ON CONFLICT DO NOTHING;
