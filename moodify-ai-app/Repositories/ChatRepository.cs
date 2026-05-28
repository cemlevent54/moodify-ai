using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using Npgsql;
using moodify_ai_app.Infrastructure;
using Newtonsoft.Json;

namespace moodify_ai_app.Repositories
{
    public class ChatSession
    {
        public Guid SessionId { get; set; }
        public Guid UserId { get; set; }
        public string Title { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class PlaylistSummary
    {
        public Guid PlaylistId { get; set; }
        public string ProposedName { get; set; }
        public string Status { get; set; }
        public List<string> Songs { get; set; }
        public string SpotifyUrl { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ChatRepository
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        public List<ChatSession> GetUserSessions(Guid userId, int limit = 0)
        {
            var sessions = new List<ChatSession>();
            using (var conn = DbConnectionHelper.GetConnection())
            {
                conn.Open();
                string sql = "SELECT session_id, user_id, title, created_at FROM chat_sessions WHERE user_id = @userId ORDER BY created_at DESC";
                if (limit > 0) sql += " LIMIT @limit";
                using (var cmd = new NpgsqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("userId", userId);
                    if (limit > 0) cmd.Parameters.AddWithValue("limit", limit);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            sessions.Add(new ChatSession
                            {
                                SessionId = reader.GetGuid(0),
                                UserId = reader.GetGuid(1),
                                Title = reader.IsDBNull(2) ? "Sohbet" : reader.GetString(2),
                                CreatedAt = reader.GetDateTime(3)
                            });
                        }
                    }
                }
            }
            return sessions;
        }

        public Guid CreateSession(Guid userId, string title)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "INSERT INTO chat_sessions (user_id, title) VALUES (@userId, @title) RETURNING session_id";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@userId", userId);
                    command.Parameters.AddWithValue("@title", (object)title ?? DBNull.Value);
                    return (Guid)command.ExecuteScalar();
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error creating session"); throw; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public Guid SaveMessage(Guid sessionId, int senderType, string content, bool isActionable = false, object actionData = null)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = @"
                    INSERT INTO messages (session_id, sender_type, content, is_actionable, action_data) 
                    VALUES (@sid, @type, @content, @act, @data)
                    RETURNING message_id";
                
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@type", senderType);
                    command.Parameters.AddWithValue("@content", content);
                    command.Parameters.AddWithValue("@act", isActionable);
                    command.Parameters.AddWithValue("@data", actionData != null ? JsonConvert.SerializeObject(actionData) : (object)DBNull.Value);
                    if (actionData != null) command.Parameters["@data"].NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Jsonb;

                    return (Guid)command.ExecuteScalar();
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error saving message"); throw; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public List<dynamic> GetSessionMessagesFull(Guid sessionId, int limit = 50)
        {
            var messages = new List<dynamic>();
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = @"
                    SELECT m.message_id, m.sender_type, m.content, m.is_actionable, m.action_data,
                           p.playlist_id as draft_id, p.proposed_name, p.raw_songs_data,
                           p.status, p.spotify_playlist_url
                    FROM messages m
                    LEFT JOIN playlists p ON m.message_id = p.trigger_message_id
                    WHERE m.session_id = @sid
                    ORDER BY m.sent_at ASC
                    LIMIT @limit";

                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@limit", limit);
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            messages.Add(new {
                                MessageId = reader.GetGuid(0),
                                Role = reader.GetInt32(1),
                                Content = reader.GetString(2),
                                IsActionable = reader.GetBoolean(3),
                                ActionData = reader.IsDBNull(4) ? null : JsonConvert.DeserializeObject<dynamic>(reader.GetString(4)),
                                DraftId = reader.IsDBNull(5) ? (Guid?)null : reader.GetGuid(5),
                                PlaylistName = reader.IsDBNull(6) ? null : reader.GetString(6),
                                Songs = reader.IsDBNull(7) ? null : JsonConvert.DeserializeObject<List<string>>(reader.GetString(7)),
                                PlaylistStatus = reader.IsDBNull(8) ? null : reader.GetString(8),
                                PlaylistSpotifyUrl = reader.IsDBNull(9) ? null : reader.GetString(9)
                            });
                        }
                    }
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error fetching full messages"); }
            finally { DbConnectionHelper.SafeClose(connection); }
            return messages;
        }

        public List<(int Role, string Content)> GetSessionMessages(Guid sessionId, int limit = 10)
        {
            var messages = new List<(int Role, string Content)>();
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "SELECT sender_type, content FROM messages WHERE session_id = @sid ORDER BY sent_at ASC LIMIT @limit";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@limit", limit);
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read()) messages.Add((reader.GetInt32(0), reader.GetString(1)));
                    }
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error fetching messages"); }
            finally { DbConnectionHelper.SafeClose(connection); }
            return messages;
        }

        public Guid CreatePendingPlaylist(Guid sessionId, string name, List<string> songs, Guid triggerMessageId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = @"
                    INSERT INTO playlists (session_id, proposed_name, raw_songs_data, trigger_message_id, status) 
                    VALUES (@sid, @name, @songs, @tmid, 'Pending') 
                    RETURNING playlist_id";
                
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@name", name);
                    command.Parameters.AddWithValue("@songs", JsonConvert.SerializeObject(songs));
                    command.Parameters["@songs"].NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Jsonb;
                    command.Parameters.AddWithValue("@tmid", triggerMessageId);
                    
                    return (Guid)command.ExecuteScalar();
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error creating playlist draft"); throw; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public bool IsSessionOwnedByUser(Guid sessionId, Guid userId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "SELECT COUNT(1) FROM chat_sessions WHERE session_id = @sid AND user_id = @uid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@uid", userId);
                    long count = Convert.ToInt64(command.ExecuteScalar());
                    return count > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error checking session ownership");
                return false;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public bool IsPlaylistOwnedByUser(Guid playlistId, Guid userId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = @"
                    SELECT COUNT(1) 
                    FROM playlists p 
                    JOIN chat_sessions s ON p.session_id = s.session_id 
                    WHERE p.playlist_id = @pid AND s.user_id = @uid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@pid", playlistId);
                    command.Parameters.AddWithValue("@uid", userId);
                    long count = Convert.ToInt64(command.ExecuteScalar());
                    return count > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error checking playlist ownership");
                return false;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public (Guid PlaylistId, Guid SessionId, string ProposedName, List<string> Songs, string Status)? GetPlaylistById(Guid playlistId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "SELECT playlist_id, session_id, proposed_name, raw_songs_data, status FROM playlists WHERE playlist_id = @pid LIMIT 1";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@pid", playlistId);
                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            string songsJson = reader.IsDBNull(3) ? "[]" : reader.GetString(3);
                            return (
                                PlaylistId: reader.GetGuid(0),
                                SessionId: reader.GetGuid(1),
                                ProposedName: reader.GetString(2),
                                Songs: JsonConvert.DeserializeObject<List<string>>(songsJson),
                                Status: reader.IsDBNull(4) ? "Pending" : reader.GetString(4)
                            );
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error fetching playlist by ID");
            }
            finally { DbConnectionHelper.SafeClose(connection); }
            return null;
        }

        public bool UpdatePlaylistStatus(Guid playlistId, string status)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "UPDATE playlists SET status = @status WHERE playlist_id = @pid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@pid", playlistId);
                    command.Parameters.AddWithValue("@status", status);
                    return command.ExecuteNonQuery() > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error updating playlist status");
                return false;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        /// <summary>
        /// Oturumdaki taslak playlist'lerden şarkı satırlarını birleştirir (Spotify 403 fallback).
        /// </summary>
        public List<(string Name, string Artist)> GetSessionSongLabels(Guid sessionId)
        {
            var labels = new List<(string Name, string Artist)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pl in GetSessionPlaylists(sessionId).OrderByDescending(p => p.CreatedAt))
            {
                if (pl.Songs == null) continue;
                foreach (var line in pl.Songs)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var key = line.Trim();
                    if (!seen.Add(key)) continue;
                    ParseSongLine(key, out var name, out var artist);
                    labels.Add((name, artist));
                }
            }
            return labels;
        }

        private static void ParseSongLine(string line, out string name, out string artist)
        {
            var idx = line.IndexOf(" - ", StringComparison.Ordinal);
            if (idx > 0)
            {
                artist = line.Substring(0, idx).Trim();
                name = line.Substring(idx + 3).Trim();
            }
            else
            {
                name = line.Trim();
                artist = string.Empty;
            }
        }

        private static bool SongLineMatchesRemoval(string line, string name, string artist)
        {
            if (string.IsNullOrWhiteSpace(line)) return false;
            ParseSongLine(line.Trim(), out var n, out var a);
            return string.Equals(n, name ?? "", StringComparison.OrdinalIgnoreCase)
                && string.Equals(a, artist ?? "", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Oturum taslaklarından (raw_songs_data) eşleşen şarkı satırını kaldırır.
        /// </summary>
        public int RemoveSongFromSessionDrafts(Guid sessionId, string name, string artist)
        {
            int removed = 0;
            foreach (var pl in GetSessionPlaylists(sessionId))
            {
                var songs = pl.Songs ?? new List<string>();
                var kept = songs.Where(line => !SongLineMatchesRemoval(line, name, artist)).ToList();
                if (kept.Count == songs.Count) continue;
                if (UpdatePlaylistRawSongs(pl.PlaylistId, kept))
                    removed += songs.Count - kept.Count;
            }
            return removed;
        }

        public bool UpdatePlaylistRawSongs(Guid playlistId, List<string> songs)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "UPDATE playlists SET raw_songs_data = @json::jsonb WHERE playlist_id = @pid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@pid", playlistId);
                    command.Parameters.AddWithValue("@json", JsonConvert.SerializeObject(songs ?? new List<string>()));
                    return command.ExecuteNonQuery() > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error updating playlist raw_songs_data");
                return false;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public bool IsSessionSpotifyPlaylistForUser(Guid sessionId, Guid userId, string spotifyPlaylistId)
        {
            if (!IsSessionOwnedByUser(sessionId, userId)) return false;
            var sessionPl = GetSessionSpotifyPlaylist(sessionId);
            if (!sessionPl.HasValue) return false;
            var expected = SpotifyPlaylistIdHelper.Normalize(sessionPl.Value.PlaylistId);
            var actual = SpotifyPlaylistIdHelper.Normalize(spotifyPlaylistId);
            return !string.IsNullOrEmpty(expected) && expected == actual;
        }

        public List<PlaylistSummary> GetSessionPlaylists(Guid sessionId)
        {
            var playlists = new List<PlaylistSummary>();
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = @"
                    SELECT playlist_id, proposed_name, status, raw_songs_data, spotify_playlist_url, created_at
                    FROM playlists
                    WHERE session_id = @sid
                    ORDER BY created_at ASC";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            string songsJson = reader.IsDBNull(3) ? "[]" : reader.GetString(3);
                            playlists.Add(new PlaylistSummary
                            {
                                PlaylistId = reader.GetGuid(0),
                                ProposedName = reader.IsDBNull(1) ? "Müzik Listesi" : reader.GetString(1),
                                Status = reader.IsDBNull(2) ? "Pending" : reader.GetString(2),
                                Songs = JsonConvert.DeserializeObject<List<string>>(songsJson) ?? new List<string>(),
                                SpotifyUrl = reader.IsDBNull(4) ? null : reader.GetString(4),
                                CreatedAt = reader.GetDateTime(5)
                            });
                        }
                    }
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error fetching session playlists"); }
            finally { DbConnectionHelper.SafeClose(connection); }
            return playlists;
        }

        public bool UpdatePlaylistStatusAndUrl(Guid playlistId, string status, string spotifyUrl, string spotifyPlaylistId = null)
        {
            NpgsqlConnection connection = null;
            try
            {
                var normalizedId = SpotifyPlaylistIdHelper.Normalize(spotifyPlaylistId)
                    ?? SpotifyPlaylistIdHelper.Normalize(spotifyUrl);

                connection = DbConnectionHelper.OpenConnection();
                string query = @"UPDATE playlists
                                 SET status = @status,
                                     spotify_playlist_url = @url,
                                     spotify_playlist_id = COALESCE(@spid, spotify_playlist_id)
                                 WHERE playlist_id = @pid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@pid", playlistId);
                    command.Parameters.AddWithValue("@status", status);
                    command.Parameters.AddWithValue("@url", (object)spotifyUrl ?? DBNull.Value);
                    command.Parameters.AddWithValue("@spid", (object)normalizedId ?? DBNull.Value);
                    return command.ExecuteNonQuery() > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error updating playlist status and URL");
                return false;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public (string PlaylistId, string PlaylistUrl, string PlaylistName)? GetSessionSpotifyPlaylist(Guid sessionId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "SELECT spotify_playlist_id, spotify_playlist_url, spotify_playlist_name FROM chat_sessions WHERE session_id = @sid LIMIT 1";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read() && !reader.IsDBNull(0))
                        {
                            return (
                                PlaylistId:   reader.GetString(0),
                                PlaylistUrl:  reader.IsDBNull(1) ? null : reader.GetString(1),
                                PlaylistName: reader.IsDBNull(2) ? null : reader.GetString(2)
                            );
                        }
                    }
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error fetching session Spotify playlist"); }
            finally { DbConnectionHelper.SafeClose(connection); }
            return null;
        }

        public bool SetSessionSpotifyPlaylist(Guid sessionId, string playlistId, string playlistUrl, string playlistName)
        {
            NpgsqlConnection connection = null;
            try
            {
                var normalizedId = SpotifyPlaylistIdHelper.Normalize(playlistId)
                    ?? SpotifyPlaylistIdHelper.Normalize(playlistUrl);
                if (string.IsNullOrEmpty(normalizedId))
                {
                    _logger.Warn($"SetSessionSpotifyPlaylist: empty playlist id. sessionId={sessionId}");
                    return false;
                }

                connection = DbConnectionHelper.OpenConnection();
                string query = @"UPDATE chat_sessions
                                 SET spotify_playlist_id   = @pid,
                                     spotify_playlist_url  = @url,
                                     spotify_playlist_name = @name
                                 WHERE session_id = @sid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid",  sessionId);
                    command.Parameters.AddWithValue("@pid",  normalizedId);
                    command.Parameters.AddWithValue("@url",  (object)playlistUrl  ?? DBNull.Value);
                    command.Parameters.AddWithValue("@name", (object)playlistName ?? DBNull.Value);
                    var rows = command.ExecuteNonQuery();
                    if (rows == 0)
                        _logger.Warn($"SetSessionSpotifyPlaylist: no chat_sessions row updated. sessionId={sessionId}");
                    return rows > 0;
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error setting session Spotify playlist"); return false; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        // Phase 3.A.2 — Regenerate flow helpers
        // Returns sessionId + senderType + sentAt for a given messageId. Null if not found.
        public (Guid SessionId, int SenderType, DateTime SentAt)? GetMessageInfo(Guid messageId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "SELECT session_id, sender_type, sent_at FROM messages WHERE message_id = @mid LIMIT 1";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@mid", messageId);
                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return (
                                SessionId: reader.GetGuid(0),
                                SenderType: reader.GetInt32(1),
                                SentAt: reader.GetDateTime(2)
                            );
                        }
                    }
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error fetching message info"); }
            finally { DbConnectionHelper.SafeClose(connection); }
            return null;
        }

        public string GetLastUserMessageBefore(Guid sessionId, DateTime beforeSentAt)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = @"SELECT content FROM messages
                                 WHERE session_id = @sid AND sender_type = 1 AND sent_at < @before
                                 ORDER BY sent_at DESC LIMIT 1";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@before", beforeSentAt);
                    var result = command.ExecuteScalar();
                    return result == null || result == DBNull.Value ? null : (string)result;
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error fetching last user message"); return null; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        // Deletes a single message (and its linked draft playlist via ON DELETE CASCADE on trigger_message_id).
        // Returns true if exactly one row was removed.
        public bool DeleteMessage(Guid messageId, Guid sessionId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "DELETE FROM messages WHERE message_id = @mid AND session_id = @sid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@mid", messageId);
                    command.Parameters.AddWithValue("@sid", sessionId);
                    return command.ExecuteNonQuery() > 0;
                }
            }
            catch (Exception ex) { _logger.Error(ex, $"Error deleting message {messageId}"); return false; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        // Belt-and-suspenders: if the schema doesn't cascade message → playlists,
        // explicitly purge any drafts pointing to the deleted AI message.
        public int DeleteDraftsForMessage(Guid messageId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "DELETE FROM playlists WHERE trigger_message_id = @mid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@mid", messageId);
                    return command.ExecuteNonQuery();
                }
            }
            catch (Exception ex) { _logger.Error(ex, $"Error deleting drafts for message {messageId}"); return 0; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public bool DeleteSession(Guid sessionId, Guid userId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                // ON DELETE CASCADE on chat_sessions -> messages, playlists -> playlist_songs
                // (defined in 001_initial_schema.sql) wipes the entire session subtree atomically.
                // The user_id predicate is the IDOR guard: a row only deletes when the
                // session truly belongs to the caller; otherwise 0 rows affected -> returns false.
                string query = "DELETE FROM chat_sessions WHERE session_id = @sid AND user_id = @uid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@uid", userId);
                    return command.ExecuteNonQuery() > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Error deleting session {sessionId} for user {userId}");
                return false;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public bool UpdateSessionTitle(Guid sessionId, string title)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "UPDATE chat_sessions SET title = @title WHERE session_id = @sid";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@sid", sessionId);
                    command.Parameters.AddWithValue("@title", title);
                    return command.ExecuteNonQuery() > 0;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error updating session title");
                return false;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
        }
    }
}

