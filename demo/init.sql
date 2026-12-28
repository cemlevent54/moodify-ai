-- Runs once, when the demo database volume is empty: schema first, then demo data.
\set ON_ERROR_STOP on
\i /demo/migrations/001_initial_schema.sql
\i /demo/migrations/002_add_refresh_token.sql
\i /demo/migrations/003_upgrade_for_ai_pipeline.sql
\i /demo/migrations/004_rate_limits_table.sql
\i /demo/migrations/005_session_spotify_playlist.sql
\i /demo/migrations/006_add_spotify_profile_fields.sql
\i /demo/migrations/007_add_spotify_scopes.sql
\i /demo/migrations/008_drop_unused_songs_tables.sql
\i /demo/seed.sql
