-- =========================================================
-- MIGRATION 003: Upgrade Schema for AI Pipeline & Actions
-- =========================================================

-- 1. Mesajlar tablosuna aksiyon yeteneği ekleyelim
ALTER TABLE messages 
ADD COLUMN IF NOT EXISTS is_actionable BOOLEAN DEFAULT FALSE,
ADD COLUMN IF NOT EXISTS action_data JSONB;

-- 2. Playlists tablosuna LLM'den gelen ham şarkı listesini saklamak için alan ekleyelim
-- Bu alan, Spotify araması yapılmadan önceki "Hans Zimmer - Time" gibi ham metinleri tutar.
ALTER TABLE playlists
ADD COLUMN IF NOT EXISTS raw_songs_data JSONB;

-- 3. Playlists tablosuna hangi mesajdan (action) kaynaklandığını bilmek için opsiyonel bir link
ALTER TABLE playlists
ADD COLUMN IF NOT EXISTS trigger_message_id UUID;

-- Indexing for performance
CREATE INDEX IF NOT EXISTS idx_messages_is_actionable ON messages(is_actionable);
