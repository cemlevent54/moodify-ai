-- Migration 006: Add Spotify profile fields to users
-- Caches the user's Spotify display name and avatar URL so that the
-- chat sidebar can render the real profile without an extra Spotify
-- API round-trip on every page load.
--
-- The cascade chain (chat_sessions -> messages, playlists -> playlist_songs)
-- is already defined in 001_initial_schema.sql, so no FK changes here.
-- Re-running this migration is safe: IF NOT EXISTS keeps it idempotent.

ALTER TABLE users
    ADD COLUMN IF NOT EXISTS spotify_avatar_url   TEXT,
    ADD COLUMN IF NOT EXISTS spotify_display_name VARCHAR(150);
