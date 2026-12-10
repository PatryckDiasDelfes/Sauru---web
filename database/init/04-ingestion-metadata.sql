ALTER TABLE sauru.data_ingestion_log
    ADD COLUMN IF NOT EXISTS load_kind VARCHAR(20) NOT NULL DEFAULT 'undocumented'
        CHECK (load_kind IN ('undocumented', 'official', 'synthetic')),
    ADD COLUMN IF NOT EXISTS source_reference TEXT,
    ADD COLUMN IF NOT EXISTS expected_record_count BIGINT CHECK (expected_record_count >= 0);
