-- Migration 007: Add Spotify scopes field to users
-- Stores the scopes that the user has authorized, allowing us to
-- detect if their tokens lack the newly introduced premium scopes
-- and prompt them for re-authorization.

ALTER TABLE users
    ADD COLUMN IF NOT EXISTS spotify_scopes TEXT;
