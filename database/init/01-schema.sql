-- SAURU — PostgreSQL 17 Schema Definition
-- All identifiers in English; CNES, IBGE and bed codes stored as text/char to preserve leading zeros.

CREATE SCHEMA IF NOT EXISTS sauru;
SET search_path TO sauru, public;

-- ============================================================================
-- Operational & Governance Tables
-- ============================================================================

CREATE TABLE IF NOT EXISTS sauru.manager_user (
    id             BIGSERIAL PRIMARY KEY,
    login          VARCHAR(100) NOT NULL,
    email          VARCHAR(200) NOT NULL,
    name           VARCHAR(150) NOT NULL,
    role           VARCHAR(60)  NOT NULL DEFAULT 'RegionalManager',
    password_hash  TEXT         NOT NULL,
    session_stamp  VARCHAR(64)  NOT NULL DEFAULT gen_random_uuid()::text,
    active         BOOLEAN      NOT NULL DEFAULT TRUE,
    last_access_at TIMESTAMPTZ,
    created_at     TIMESTAMPTZ  NOT NULL DEFAULT now(),
    updated_at     TIMESTAMPTZ  NOT NULL DEFAULT now(),
    CONSTRAINT uk_sauru_manager_user_login UNIQUE (login),
    CONSTRAINT uk_sauru_manager_user_email UNIQUE (email)
);

CREATE UNIQUE INDEX IF NOT EXISTS ix_sauru_manager_user_login_lower
    ON sauru.manager_user (lower(login));
CREATE UNIQUE INDEX IF NOT EXISTS ix_sauru_manager_user_email_lower
    ON sauru.manager_user (lower(email));

CREATE TABLE IF NOT EXISTS sauru.data_ingestion_log (
    dataset_name VARCHAR(120) PRIMARY KEY,
    source_name  VARCHAR(100) NOT NULL,
    period_label VARCHAR(60)  NOT NULL,
    record_count BIGINT       NOT NULL DEFAULT 0,
    status       VARCHAR(40)  NOT NULL DEFAULT 'Completo',
    loaded_at    TIMESTAMPTZ  NOT NULL DEFAULT now()
);

-- ============================================================================
-- Reference Code Tables (CNES & CID-10)
-- ============================================================================

CREATE TABLE IF NOT EXISTS sauru.bed_group_ref (
    bed_group_code VARCHAR(10)  PRIMARY KEY,
    description    VARCHAR(120) NOT NULL
);

CREATE TABLE IF NOT EXISTS sauru.bed_type_ref (
    bed_type_code VARCHAR(10)  PRIMARY KEY,
    description   VARCHAR(150) NOT NULL
);

CREATE TABLE IF NOT EXISTS sauru.cid10_chapter_ref (
    chapter     VARCHAR(10)  PRIMARY KEY,
    description VARCHAR(200) NOT NULL,
    cid_range   VARCHAR(30)  NOT NULL
);

-- ============================================================================
-- Territorial, Demographic & Network Capacity Tables (IBGE / DATASUS / CNES)
-- ============================================================================

CREATE TABLE IF NOT EXISTS sauru.municipality (
    ibge6              CHAR(6)          PRIMARY KEY,
    ibge7              CHAR(7)          NOT NULL UNIQUE,
    name               VARCHAR(120)     NOT NULL,
    health_region_code VARCHAR(10)      NOT NULL,
    health_region_name VARCHAR(120)     NOT NULL,
    macro_region_code  VARCHAR(10)      NOT NULL,
    macro_region_name  VARCHAR(120)     NOT NULL,
    latitude           DOUBLE PRECISION NOT NULL,
    longitude          DOUBLE PRECISION NOT NULL,
    altitude_m         INTEGER,
    area_km2           DOUBLE PRECISION,
    is_capital         BOOLEAN          NOT NULL DEFAULT FALSE
);

CREATE INDEX IF NOT EXISTS ix_sauru_municipality_health_region
    ON sauru.municipality (health_region_code);

CREATE TABLE IF NOT EXISTS sauru.municipality_distance (
    origin_ibge6      CHAR(6)          NOT NULL,
    destination_ibge6 CHAR(6)          NOT NULL,
    distance_km       DOUBLE PRECISION NOT NULL,
    PRIMARY KEY (origin_ibge6, destination_ibge6)
);

CREATE INDEX IF NOT EXISTS ix_sauru_municipality_distance_origin
    ON sauru.municipality_distance (origin_ibge6, distance_km);

CREATE TABLE IF NOT EXISTS sauru.population (
    ibge6      CHAR(6)      NOT NULL,
    ibge7      CHAR(7)      NOT NULL,
    year       SMALLINT     NOT NULL,
    population INTEGER      NOT NULL,
    source     VARCHAR(100) NOT NULL,
    PRIMARY KEY (ibge6, year)
);

CREATE TABLE IF NOT EXISTS sauru.establishment (
    cnes                  CHAR(7)          PRIMARY KEY,
    ibge6                 CHAR(6)          NOT NULL,
    trade_name            VARCHAR(150),
    legal_name            VARCHAR(150)     NOT NULL,
    unit_type_code        VARCHAR(10),
    unit_type             VARCHAR(120),
    legal_nature_code     VARCHAR(10),
    legal_nature          VARCHAR(60),
    management            VARCHAR(30),
    serves_sus_outpatient BOOLEAN          NOT NULL DEFAULT FALSE,
    has_hospital_care     BOOLEAN          NOT NULL DEFAULT FALSE,
    has_surgical_center   BOOLEAN          NOT NULL DEFAULT FALSE,
    has_obstetric_center  BOOLEAN          NOT NULL DEFAULT FALSE,
    has_neonatal_center   BOOLEAN          NOT NULL DEFAULT FALSE,
    service_shift         VARCHAR(150),
    latitude              DOUBLE PRECISION,
    longitude             DOUBLE PRECISION,
    active                BOOLEAN          NOT NULL DEFAULT TRUE
);

CREATE INDEX IF NOT EXISTS ix_sauru_establishment_ibge6
    ON sauru.establishment (ibge6);
CREATE INDEX IF NOT EXISTS ix_sauru_establishment_hospital
    ON sauru.establishment (ibge6, has_hospital_care, active);

-- Note: cnes is intentionally not FK-constrained to establishment because historical CNES
-- records include establishments deactivated/excluded from the current CNES snapshot.
CREATE TABLE IF NOT EXISTS sauru.monthly_bed (
    reference_month CHAR(7)     NOT NULL,
    cnes            CHAR(7)     NOT NULL,
    ibge6           CHAR(6)     NOT NULL,
    bed_group_code  VARCHAR(10) NOT NULL,
    bed_type_code   VARCHAR(10) NOT NULL,
    existing_beds   INTEGER     NOT NULL,
    sus_beds        INTEGER     NOT NULL,
    non_sus_beds    INTEGER     NOT NULL,
    PRIMARY KEY (reference_month, cnes, bed_group_code, bed_type_code)
);

CREATE INDEX IF NOT EXISTS ix_sauru_monthly_bed_month_ibge6
    ON sauru.monthly_bed (reference_month, ibge6);
CREATE INDEX IF NOT EXISTS ix_sauru_monthly_bed_month_cnes
    ON sauru.monthly_bed (reference_month, cnes);
CREATE INDEX IF NOT EXISTS ix_sauru_monthly_bed_month_type
    ON sauru.monthly_bed (reference_month, bed_type_code, bed_group_code);

-- ============================================================================
-- Demand, Flow & Surveillance Tables (SIH/SUS & SIVEP-Gripe)
-- ============================================================================

CREATE TABLE IF NOT EXISTS sauru.monthly_admission (
    reference_month CHAR(7)        NOT NULL,
    ibge6           CHAR(6)        NOT NULL,
    cid_chapter     VARCHAR(10)    NOT NULL,
    care_character  VARCHAR(20)    NOT NULL,
    admissions      INTEGER        NOT NULL,
    icu_admissions  INTEGER        NOT NULL,
    patient_days    INTEGER        NOT NULL,
    icu_days        INTEGER        NOT NULL,
    deaths          INTEGER        NOT NULL,
    total_value     NUMERIC(14, 2) NOT NULL,
    PRIMARY KEY (reference_month, ibge6, cid_chapter, care_character)
);

CREATE INDEX IF NOT EXISTS ix_sauru_monthly_admission_month_ibge6
    ON sauru.monthly_admission (reference_month, ibge6);
CREATE INDEX IF NOT EXISTS ix_sauru_monthly_admission_ibge6_month
    ON sauru.monthly_admission (ibge6, reference_month);

-- Note: residence_ibge6 may reference out-of-state municipalities hospitalized in SC.
CREATE TABLE IF NOT EXISTS sauru.patient_flow (
    reference_month       CHAR(7)        NOT NULL,
    residence_ibge6       CHAR(6)        NOT NULL,
    hospitalization_ibge6 CHAR(6)        NOT NULL,
    admissions            INTEGER        NOT NULL,
    patient_days          INTEGER        NOT NULL,
    total_value           NUMERIC(14, 2) NOT NULL,
    PRIMARY KEY (reference_month, residence_ibge6, hospitalization_ibge6)
);

CREATE INDEX IF NOT EXISTS ix_sauru_patient_flow_hosp_month
    ON sauru.patient_flow (hospitalization_ibge6, reference_month);
CREATE INDEX IF NOT EXISTS ix_sauru_patient_flow_res_month
    ON sauru.patient_flow (residence_ibge6, reference_month);

CREATE TABLE IF NOT EXISTS sauru.srag_weekly (
    week_start      DATE    NOT NULL,
    residence_ibge6 CHAR(6) NOT NULL,
    cases           INTEGER NOT NULL,
    hospitalized    INTEGER NOT NULL,
    icu             INTEGER NOT NULL,
    deaths          INTEGER NOT NULL,
    covid19         INTEGER NOT NULL,
    influenza       INTEGER NOT NULL,
    rsv             INTEGER NOT NULL,
    PRIMARY KEY (week_start, residence_ibge6)
);

CREATE INDEX IF NOT EXISTS ix_sauru_srag_weekly_res_week
    ON sauru.srag_weekly (residence_ibge6, week_start);

-- ============================================================================
-- Manager Transfer Decisions (RN-09 — keeps official data immutable)
-- ============================================================================

CREATE TABLE IF NOT EXISTS sauru.transfer_decision (
    id                      BIGSERIAL        PRIMARY KEY,
    health_region_code      VARCHAR(10)      NOT NULL,
    reference_month         CHAR(7)          NOT NULL,
    bed_type                VARCHAR(20)      NOT NULL,
    origin_ibge6            CHAR(6)          NOT NULL,
    origin_name             VARCHAR(120)     NOT NULL,
    origin_cnes             CHAR(7),
    destination_ibge6       CHAR(6)          NOT NULL,
    destination_name        VARCHAR(120)     NOT NULL,
    destination_cnes        CHAR(7),
    bed_count               INTEGER          NOT NULL CHECK (bed_count > 0),
    status                  VARCHAR(20)      NOT NULL CHECK (status IN ('approved', 'rejected')),
    origin_rate_before      DOUBLE PRECISION NOT NULL,
    origin_rate_after       DOUBLE PRECISION NOT NULL,
    destination_rate_before DOUBLE PRECISION NOT NULL,
    destination_rate_after  DOUBLE PRECISION NOT NULL,
    distance_km             DOUBLE PRECISION NOT NULL DEFAULT 0,
    decided_by_user_id      BIGINT           REFERENCES sauru.manager_user(id),
    decided_at              TIMESTAMPTZ      NOT NULL DEFAULT now(),
    note                    TEXT,
    simulated               BOOLEAN          NOT NULL DEFAULT TRUE
);

CREATE INDEX IF NOT EXISTS ix_sauru_transfer_decision_lookup
    ON sauru.transfer_decision (reference_month, bed_type, status);
CREATE INDEX IF NOT EXISTS ix_sauru_transfer_decision_region
    ON sauru.transfer_decision (health_region_code, decided_at DESC);
