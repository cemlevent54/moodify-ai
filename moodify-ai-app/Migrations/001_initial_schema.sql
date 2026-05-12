-- PostgreSQL / Supabase Compatible Schema
-- UUID generation extension
CREATE EXTENSION IF NOT EXISTS "pgcrypto";
-- =========================================================
-- 1. USERS
-- =========================================================
CREATE TABLE users (
    user_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    username VARCHAR(50) UNIQUE NOT NULL,
    email VARCHAR(100) UNIQUE NOT NULL,
    password_hash VARCHAR(256) NOT NULL,
    -- Store hashed passwords only (e.g. bcrypt)
    full_name VARCHAR(100) NOT NULL,
    spotify_user_id VARCHAR(100),
    spotify_refresh_token TEXT,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);
-- =========================================================
-- 2. CHAT SESSIONS
-- =========================================================
CREATE TABLE chat_sessions (
    session_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id UUID NOT NULL,
    title VARCHAR(150),
    is_active BOOLEAN DEFAULT TRUE,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_chat_sessions_users FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE
);
CREATE INDEX idx_chat_sessions_user_id ON chat_sessions(user_id);
-- =========================================================
-- 3. MESSAGES
-- =========================================================
CREATE TABLE messages (
    message_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    session_id UUID NOT NULL,
    sender_type SMALLINT NOT NULL,
    -- 1 = User
    -- 2 = AI_Assistant
    -- 3 = System
    content TEXT NOT NULL,
    sent_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_messages_chat_sessions FOREIGN KEY (session_id) REFERENCES chat_sessions(session_id) ON DELETE CASCADE
);
CREATE INDEX idx_messages_session_id ON messages(session_id);
CREATE INDEX idx_messages_sent_at ON messages(sent_at);
-- =========================================================
-- 4. PLAYLISTS
-- =========================================================
CREATE TABLE playlists (
    playlist_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    session_id UUID NOT NULL,
    proposed_name VARCHAR(150) NOT NULL,
    status VARCHAR(50) DEFAULT 'Pending',
    -- Pending
    -- Approved
    -- Cancelled
    -- SavedToSpotify
    spotify_playlist_id VARCHAR(100),
    spotify_playlist_url TEXT,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_playlists_chat_sessions FOREIGN KEY (session_id) REFERENCES chat_sessions(session_id) ON DELETE CASCADE
);
CREATE INDEX idx_playlists_session_id ON playlists(session_id);
-- =========================================================
-- 5. SONGS
-- =========================================================
CREATE TABLE songs (
    song_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    spotify_track_id VARCHAR(100) UNIQUE,
    -- Spotify track ID
    song_name VARCHAR(255) NOT NULL,
    artist_name VARCHAR(255) NOT NULL,
    album_name VARCHAR(255),
    duration_ms INT,
    preview_url TEXT,
    spotify_url TEXT,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);
CREATE INDEX idx_songs_spotify_track_id ON songs(spotify_track_id);
CREATE INDEX idx_songs_song_name ON songs(song_name);
-- =========================================================
-- 6. PLAYLIST SONGS (JUNCTION TABLE)
-- =========================================================
CREATE TABLE playlist_songs (
    playlist_song_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    playlist_id UUID NOT NULL,
    song_id UUID NOT NULL,
    song_order INT NOT NULL,
    added_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_playlist_songs_playlists FOREIGN KEY (playlist_id) REFERENCES playlists(playlist_id) ON DELETE CASCADE,
    CONSTRAINT fk_playlist_songs_songs FOREIGN KEY (song_id) REFERENCES songs(song_id) ON DELETE CASCADE,
    CONSTRAINT uq_playlist_song_unique UNIQUE (playlist_id, song_id),
    CONSTRAINT uq_playlist_song_order UNIQUE (playlist_id, song_order)
);
CREATE INDEX idx_playlist_songs_playlist_id ON playlist_songs(playlist_id);
CREATE INDEX idx_playlist_songs_song_id ON playlist_songs(song_id);