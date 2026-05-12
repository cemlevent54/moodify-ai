-- =========================================================
-- MIGRATION 002: Add Refresh Token to Users Table
-- =========================================================

-- Bu script, kullanıcıların oturumlarını uzun süreli açık tutabilmeleri 
-- (Refresh Token mekanizması) için gerekli alanları 'users' tablosuna ekler.

ALTER TABLE users 
ADD COLUMN IF NOT EXISTS app_refresh_token TEXT,
ADD COLUMN IF NOT EXISTS refresh_token_expiry TIMESTAMP;

-- JWT ve Refresh token kontrolü yaparken performans sağlaması için index eklenebilir
CREATE INDEX IF NOT EXISTS idx_users_refresh_token ON users(app_refresh_token);
