-- Migration: Create rate_limits table for persistent in-app rate limiting
-- Created At: 2026-05-18

CREATE TABLE IF NOT EXISTS rate_limits (
    key VARCHAR(255) PRIMARY KEY,
    count INT NOT NULL DEFAULT 1,
    expires_at TIMESTAMP WITH TIME ZONE NOT NULL
);

-- Süresi geçmiş kayıtların temizliğini hızlandırmak için indeks ekliyoruz
CREATE INDEX IF NOT EXISTS idx_rate_limits_expires_at ON rate_limits(expires_at);
