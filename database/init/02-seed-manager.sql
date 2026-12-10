-- SAURU — Default Regional Manager Seed (idempotent)
-- Initial password: Sauru@2026 (PBKDF2-SHA256, 600000 iterations), synchronized on startup when Manager:* env vars are set.

SET search_path TO sauru, public;

INSERT INTO sauru.manager_user (login, email, name, role, password_hash, active)
VALUES (
    'gestor.regional',
    'gestor@saude.sc.gov.br',
    'Gestor Regional de Saúde',
    'RegionalManager',
    'PBKDF2-SHA256$600000$S9brIkDJ5RZivxQeSfEKXg==$83t+4Zjqo0rDqKw3zUSAIdKOIh5u80/Q5hPrURQ0uAI=',
    TRUE
)
ON CONFLICT (login) DO NOTHING;
