-- Migration 008: Drop unused songs and playlist_songs tables
-- Since song lists are persisted as a JSON array inside the raw_songs_data column
-- of the playlists table, the relational songs and playlist_songs tables are unused.

DROP TABLE IF EXISTS playlist_songs CASCADE;
DROP TABLE IF EXISTS songs CASCADE;
