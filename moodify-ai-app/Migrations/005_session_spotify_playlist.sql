-- Migration 005: Add Spotify playlist tracking to chat_sessions
-- Each chat session can have ONE main Spotify playlist where all song suggestions accumulate.

ALTER TABLE chat_sessions
    ADD COLUMN IF NOT EXISTS spotify_playlist_id  VARCHAR(100),
    ADD COLUMN IF NOT EXISTS spotify_playlist_url TEXT,
    ADD COLUMN IF NOT EXISTS spotify_playlist_name VARCHAR(255);
